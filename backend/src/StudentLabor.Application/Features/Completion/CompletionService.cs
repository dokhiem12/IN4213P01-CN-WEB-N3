using StudentLabor.Application.Features.Activities;
using StudentLabor.Application.Features.Identity;
using StudentLabor.Application.Features.Notifications;
using StudentLabor.Application.Features.Registrations;
using StudentLabor.Domain;

namespace StudentLabor.Application.Features.Completion;

public sealed record CertificateDto(Guid Id, string Number, decimal TotalSessions, int RequiredSessions,
    DateTimeOffset IssuedAt, DateTimeOffset PickupFrom, DateTimeOffset? CollectedAt,
    DateTimeOffset? RevokedAt = null, string? RevocationReason = null)
{
    public static CertificateDto From(CompletionCertificate certificate) =>
        new(certificate.Id, certificate.Number, certificate.TotalSessions, certificate.RequiredSessions,
            certificate.IssuedAt, certificate.PickupFrom, certificate.CollectedAt, certificate.RevokedAt,
            certificate.RevocationReason);
}
public sealed record ReductionDto(int RequiredSessions, string EvidenceReference, DateTimeOffset DecidedAt);
public sealed record ReductionInput(int? RequiredSessions, string? EvidenceReference);
public sealed record CompletionRow(Guid StudentId, string StudentCode, string FullName, string ClassName, string Faculty,
    decimal TotalSessions, int RequiredSessions, bool IsReduced, CertificateDto? Certificate);
public enum CompletionFilter { AwaitingCertificate, ReadyForPickup, Collected }
public sealed record RevokeCertificateInput(string? Reason);
public sealed record ReductionDecisionDto(ReductionAction Action, int? RequiredSessions, string? EvidenceReference,
    DateTimeOffset DecidedAt);
public sealed record CertificatePrintDto(CertificateDto Certificate, string StudentCode, string FullName, string ClassName,
    string Faculty, bool IsReduced, StudentGender? Gender = null);

public interface ICompletionRepository
{
    Task<bool> LockStudentAsync(Guid studentId, CancellationToken ct);
    Task<LaborReduction?> FindReductionAsync(Guid studentId, CancellationToken ct);
    Task AddReductionAsync(LaborReduction reduction, CancellationToken ct);
    Task RemoveReductionAsync(LaborReduction reduction, CancellationToken ct);
    /// <summary>The student's active (not revoked) certificate.</summary>
    Task<CompletionCertificate?> FindCertificateAsync(Guid studentId, CancellationToken ct);
    Task<int> CountCertificatesAsync(Guid studentId, CancellationToken ct);
    Task<int> CountAwaitingAsync(int defaultRequired, CancellationToken ct);
    Task AddReductionDecisionAsync(LaborReductionDecision decision, CancellationToken ct);
    Task<IReadOnlyList<ReductionDecisionDto>> ReductionHistoryAsync(Guid studentId, CancellationToken ct);
    Task<CertificatePrintDto?> FindCertificateForPrintAsync(Guid certificateId, CancellationToken ct);
    Task<CompletionCertificate?> FindCertificateByIdAsync(Guid id, CancellationToken ct);
    Task AddCertificateAsync(CompletionCertificate certificate, CancellationToken ct);
    Task<Page<CompletionRow>> ListAsync(CompletionFilter filter, int defaultRequired, int page, CancellationToken ct);
}

/// <summary>
/// Completion flow of the current process: the labor office tracks sessions on its own system, may reduce the
/// requirement after checking evidence, issues a paper certificate once the requirement is met, and the student
/// collects it from the next day and submits it to the faculty outside this system.
/// </summary>
public sealed class CompletionService(ICompletionRepository repository, ILaborResultsReader results,
    IdentityService identity, ITransaction transaction, TimeProvider clock, LaborProgressPolicy policy,
    NotificationService? notifications = null)
{
    public async Task<LaborProgress> ForUserAsync(Guid userId, CancellationToken ct) =>
        await ProgressAsync((await identity.RequireStudentAsync(userId, ct)).Id, ct);

    public async Task<LaborProgress> ForStudentAsync(Guid studentId, CancellationToken ct)
    {
        await identity.FindAsync(studentId, ct);
        return await ProgressAsync(studentId, ct);
    }

    public async Task<Page<CompletionRow>> ListAsync(CompletionFilter filter, int page, CancellationToken ct)
    {
        if (!Enum.IsDefined(filter)) throw AppException.Invalid(new() { ["filter"] = ["Bộ lọc không hợp lệ."] });
        Page<CompletionRow>.Offset(page);
        return await repository.ListAsync(filter, RequirePolicy(), page, ct);
    }

    public Task<int> CountAwaitingAsync(CancellationToken ct) =>
        policy.DemoRequiredSessions is int standard ? repository.CountAwaitingAsync(standard, ct) : Task.FromResult(0);

    public async Task<IReadOnlyList<ReductionDecisionDto>> ReductionHistoryAsync(Guid studentId, CancellationToken ct)
    {
        await identity.FindAsync(studentId, ct);
        return await repository.ReductionHistoryAsync(studentId, ct);
    }

    public async Task<CertificatePrintDto> GetCertificateForPrintAsync(Guid certificateId, CancellationToken ct) =>
        await repository.FindCertificateForPrintAsync(certificateId, ct)
            ?? throw AppException.Missing("CERTIFICATE_NOT_FOUND", "Không tìm thấy giấy xác nhận.");

    public Task<LaborProgress> SetReductionAsync(Guid adminId, Guid studentId, ReductionInput input, CancellationToken ct)
    {
        var standard = RequirePolicy();
        var validation = new InputValidation();
        var evidence = validation.Required(input.EvidenceReference, 300, "evidenceReference");
        if (input.RequiredSessions is not { } required || required < 1 || required >= standard)
            validation.Add("requiredSessions", $"Nhập số buổi phải đạt từ 1 đến {standard - 1}.");
        validation.Check();

        return transaction.RunAsync(async token =>
        {
            await LockAsync(studentId, token);
            await EnsureNoCertificateAsync(studentId, token);
            var now = clock.GetUtcNow();
            var reduction = await repository.FindReductionAsync(studentId, token);
            if (reduction is null)
            {
                reduction = new LaborReduction { StudentId = studentId, EvidenceReference = evidence };
                await repository.AddReductionAsync(reduction, token);
            }
            reduction.RequiredSessions = input.RequiredSessions!.Value;
            reduction.EvidenceReference = evidence;
            reduction.DecidedBy = adminId;
            reduction.DecidedAt = now;
            await repository.AddReductionDecisionAsync(new LaborReductionDecision
            {
                StudentId = studentId, Action = ReductionAction.Set, RequiredSessions = reduction.RequiredSessions,
                EvidenceReference = evidence, DecidedBy = adminId, DecidedAt = now
            }, token);
            var progress = await ProgressAsync(studentId, token, reduction);
            if (notifications is not null && progress.Status == CompletionStatus.AwaitingCertificate)
            {
                await notifications.NotifyStudentsAsync(
                    [studentId],
                    NotificationType.CertificateEligible,
                    "Đủ điều kiện cấp giấy xác nhận",
                    "Bạn đã đủ số buổi lao động theo mức quy định và đang chờ cấp giấy xác nhận.",
                    "completion",
                    studentId,
                    token);
                await notifications.NotifyAdminsAsync(
                    NotificationType.StudentCertificateEligible,
                    "Sinh viên đủ điều kiện cấp giấy",
                    "Có sinh viên đủ số buổi sau khi cập nhật mức giảm lao động và đang chờ cấp giấy xác nhận.",
                    "student",
                    studentId,
                    token);
            }
            return progress;
        }, ct);
    }

    public Task<LaborProgress> RemoveReductionAsync(Guid adminId, Guid studentId, CancellationToken ct) =>
        transaction.RunAsync(async token =>
        {
            await LockAsync(studentId, token);
            await EnsureNoCertificateAsync(studentId, token);
            if (await repository.FindReductionAsync(studentId, token) is { } reduction)
            {
                await repository.RemoveReductionAsync(reduction, token);
                await repository.AddReductionDecisionAsync(new LaborReductionDecision
                {
                    StudentId = studentId, Action = ReductionAction.Removed, DecidedBy = adminId,
                    DecidedAt = clock.GetUtcNow()
                }, token);
            }
            return await ProgressAsync(studentId, token, removedReduction: true);
        }, ct);

    public Task<CertificateDto> IssueCertificateAsync(Guid adminId, Guid studentId, CancellationToken ct)
    {
        var standard = RequirePolicy();
        return transaction.RunAsync(async token =>
        {
            await LockAsync(studentId, token);
            if (await repository.FindCertificateAsync(studentId, token) is not null)
                throw new AppException("CERTIFICATE_ALREADY_ISSUED", "Sinh viên đã được cấp giấy xác nhận hoàn thành.");
            var required = (await repository.FindReductionAsync(studentId, token))?.RequiredSessions ?? standard;
            var total = (await results.GetTotalsAsync(studentId, token)).TotalRecognizedSessions;
            if (total < required)
                throw new AppException("NOT_ENOUGH_SESSIONS", $"Sinh viên mới có {total:0.##}/{required} buổi.");

            var student = await identity.FindAsync(studentId, token);
            var now = clock.GetUtcNow();
            // A reissue after revocation gets the next sequence number, so numbers stay unique.
            var sequence = await repository.CountCertificatesAsync(studentId, token) + 1;
            var certificate = new CompletionCertificate
            {
                StudentId = studentId,
                Number = $"DEMO-LD-{now.ToOffset(LaborCalendar.LocalOffset):yyyyMMdd}-{student.StudentCode}-{sequence:00}",
                TotalSessions = total,
                RequiredSessions = required,
                IssuedBy = adminId,
                IssuedAt = now,
                PickupFrom = LaborCalendar.NextLocalDay(now)
            };
            await repository.AddCertificateAsync(certificate, token);
            if (notifications is not null)
            {
                await notifications.NotifyStudentsAsync(
                    [studentId],
                    NotificationType.CertificateEligible,
                    "Đã cấp giấy xác nhận hoàn thành",
                    $"Giấy xác nhận số {certificate.Number} đã được cấp. Bạn có thể nhận từ ngày làm việc tiếp theo.",
                    "certificate",
                    certificate.Id,
                    token);
            }
            return CertificateDto.From(certificate);
        }, ct);
    }

    public Task<CertificateDto> CollectCertificateAsync(Guid adminId, Guid certificateId, CancellationToken ct) =>
        transaction.RunAsync(async token =>
        {
            var certificate = await repository.FindCertificateByIdAsync(certificateId, token)
                ?? throw AppException.Missing("CERTIFICATE_NOT_FOUND", "Không tìm thấy giấy xác nhận.");
            if (certificate.RevokedAt is not null)
                throw new AppException("CERTIFICATE_REVOKED", "Giấy xác nhận đã bị thu hồi.");
            if (certificate.CollectedAt is not null) return CertificateDto.From(certificate);
            var now = clock.GetUtcNow();
            if (now < certificate.PickupFrom)
                throw new AppException("CERTIFICATE_NOT_READY", "Giấy xác nhận được nhận từ ngày hôm sau ngày cấp.");
            certificate.CollectedAt = now;
            certificate.CollectedBy = adminId;
            return CertificateDto.From(certificate);
        }, ct);

    /// <summary>
    /// Revokes a certificate issued by mistake before the student collects it. The row is kept with the
    /// reason; the student returns to the matching status and a new certificate can be issued.
    /// </summary>
    public Task<CertificateDto> RevokeCertificateAsync(Guid adminId, Guid certificateId, RevokeCertificateInput input,
        CancellationToken ct)
    {
        var validation = new InputValidation();
        var reason = validation.Required(input.Reason, 500, "reason");
        validation.Check();
        return transaction.RunAsync(async token =>
        {
            var found = await repository.FindCertificateByIdAsync(certificateId, token)
                ?? throw AppException.Missing("CERTIFICATE_NOT_FOUND", "Không tìm thấy giấy xác nhận.");
            await LockAsync(found.StudentId, token);
            var certificate = await repository.FindCertificateByIdAsync(certificateId, token) ?? found;
            if (certificate.RevokedAt is not null)
            {
                if (certificate.RevocationReason != reason)
                    throw new AppException("CERTIFICATE_REVOKED", "Giấy xác nhận đã được thu hồi trước đó.");
                return CertificateDto.From(certificate);
            }
            if (certificate.CollectedAt is not null)
                throw new AppException("CERTIFICATE_COLLECTED", "Sinh viên đã nhận giấy nên không thể thu hồi trên hệ thống.");
            certificate.RevokedAt = clock.GetUtcNow();
            certificate.RevokedBy = adminId;
            certificate.RevocationReason = reason;
            return CertificateDto.From(certificate);
        }, ct);
    }

    private async Task<LaborProgress> ProgressAsync(Guid studentId, CancellationToken ct,
        LaborReduction? pendingReduction = null, bool removedReduction = false)
    {
        var totals = await results.GetTotalsAsync(studentId, ct);
        var reduction = removedReduction ? null : pendingReduction ?? await repository.FindReductionAsync(studentId, ct);
        var certificate = await repository.FindCertificateAsync(studentId, ct);
        var standard = policy.DemoRequiredSessions;
        int? required = standard is null ? null : reduction?.RequiredSessions ?? standard;
        var total = totals.TotalRecognizedSessions;
        var status = certificate switch
        {
            { CollectedAt: not null } => CompletionStatus.Collected,
            not null => CompletionStatus.ReadyForPickup,
            _ when required is null => CompletionStatus.NoPolicy,
            _ when total >= required => CompletionStatus.AwaitingCertificate,
            _ => CompletionStatus.InProgress
        };
        return new(total, totals.CompletedCount, required,
            required is int target ? Math.Max(0m, target - total) : null, required.HasValue, standard,
            required is not null && reduction is not null, status,
            certificate is null ? null : CertificateDto.From(certificate),
            reduction is null ? null : new ReductionDto(reduction.RequiredSessions, reduction.EvidenceReference, reduction.DecidedAt));
    }

    private int RequirePolicy() => policy.DemoRequiredSessions ??
        throw new AppException("COMPLETION_POLICY_MISSING", "Chưa cấu hình số buổi phải đạt (Demo:RequiredSessions).");

    private async Task LockAsync(Guid studentId, CancellationToken ct)
    {
        if (!await repository.LockStudentAsync(studentId, ct))
            throw AppException.Missing("STUDENT_NOT_FOUND", "Không tìm thấy sinh viên.");
    }

    private async Task EnsureNoCertificateAsync(Guid studentId, CancellationToken ct)
    {
        if (await repository.FindCertificateAsync(studentId, ct) is not null)
            throw new AppException("REDUCTION_LOCKED", "Sinh viên đã được cấp giấy xác nhận; không đổi mức giảm được.");
    }
}
