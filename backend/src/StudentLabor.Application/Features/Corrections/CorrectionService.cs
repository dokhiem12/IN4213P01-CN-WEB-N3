using System.Text.Json.Serialization;
using StudentLabor.Application.Features.Activities;
using StudentLabor.Application.Features.Audit;
using StudentLabor.Application.Features.Completion;
using StudentLabor.Application.Features.Identity;
using StudentLabor.Application.Features.Notifications;
using StudentLabor.Application.Features.Registrations;
using StudentLabor.Domain;

namespace StudentLabor.Application.Features.Corrections;

/// <summary>DEMO filing window awaiting group approval (docs/08, 8.3).</summary>
public sealed record CorrectionPolicy(int DeadlineDays = 30);

public sealed record CorrectionInput(AttendanceStatus? Attendance, decimal? Sessions, string? Reason);
public sealed record CorrectionDecisionInput(string? Reason);
public sealed record CorrectionDto(Guid Id, Guid ActivityId, string ActivityTitle, Guid RegistrationId, string StudentCode,
    string FullName, AttendanceStatus NewAttendance, decimal OldSessions, decimal NewSessions, string Reason,
    CorrectionStatus Status, Guid CreatedBy, string CreatedByName, DateTimeOffset CreatedAt, string? DecidedByName,
    DateTimeOffset? DecidedAt, string? DecisionReason) : IUnchangedResult
{
    /// <summary>True when the slip was already approved and nothing was written.</summary>
    [JsonIgnore]
    public bool Unchanged { get; init; }
}

/// <summary>Current effective state of one registration: the latest approved slip wins over the original result.</summary>
public sealed record CorrectionTarget(LaborActivity Activity, LaborRegistration Registration,
    AttendanceStatus? Attendance, decimal Sessions, bool LegacyHoursOnly);

public interface ICorrectionRepository
{
    Task<CorrectionTarget?> FindTargetAsync(Guid activityId, Guid registrationId, CancellationToken ct);
    Task<bool> HasPendingAsync(Guid registrationId, CancellationToken ct);
    Task AddAsync(AttendanceCorrection correction, CancellationToken ct);
    Task<Guid?> FindStudentIdAsync(Guid correctionId, CancellationToken ct);
    Task<AttendanceCorrection?> FindAsync(Guid correctionId, CancellationToken ct);
    Task AddCreditAsync(SessionCreditEntry entry, CancellationToken ct);
    Task FlushAsync(CancellationToken ct);
    Task<CorrectionDto> DescribeAsync(Guid correctionId, CancellationToken ct);
    Task<Page<CorrectionDto>> ListAsync(CorrectionStatus? status, Guid? activityId, int page, CancellationToken ct);
}

public sealed class CorrectionService(ICorrectionRepository repository, ICompletionRepository completion,
    ILaborResultsReader results, ITransaction transaction, TimeProvider clock, LaborProgressPolicy progress,
    CorrectionPolicy policy, NotificationService? notifications = null)
{
    public Task<Page<CorrectionDto>> ListAsync(CorrectionStatus? status, Guid? activityId, int page, CancellationToken ct)
    {
        Page<CorrectionDto>.Offset(page);
        return repository.ListAsync(status, activityId, page, ct);
    }

    public Task<CorrectionDto> CreateAsync(Guid adminId, Guid activityId, Guid registrationId, CorrectionInput input,
        CancellationToken ct)
    {
        var validation = new InputValidation();
        var reason = validation.Required(input.Reason, 500, "reason");
        if (input.Attendance is not { } attendance || !Enum.IsDefined(attendance))
            validation.Add("attendance", "Chọn kết quả điểm danh đúng.");
        if (input.Sessions is not { } sessions || sessions < 0 || decimal.Round(sessions, 2) != sessions)
            validation.Add("sessions", "Nhập số buổi từ 0, tối đa hai chữ số thập phân.");
        else if (input.Attendance == AttendanceStatus.Absent && sessions != 0)
            validation.Add("sessions", "Vắng mặt thì số buổi phải bằng 0.");
        validation.Check();

        return transaction.RunAsync(async token =>
        {
            var found = await RequireTargetAsync(activityId, registrationId, token);
            // Serializes two organizers filing for the same student.
            await LockAsync(found.Registration.StudentId, token);
            var target = await RequireTargetAsync(activityId, registrationId, token);
            var now = clock.GetUtcNow();
            if (target.Activity.Status != ActivityStatus.Completed)
                throw new AppException("CORRECTION_NOT_ALLOWED", "Chỉ lập phiếu cho đợt đã hoàn tất.");
            // A completed activity is locked, so UpdatedAt is the completion time.
            if (now > target.Activity.UpdatedAt.AddDays(policy.DeadlineDays))
                throw new AppException("CORRECTION_EXPIRED", $"Đã quá hạn {policy.DeadlineDays} ngày để lập phiếu.");
            if (target.Registration.Status is not (RegistrationStatus.Completed or RegistrationStatus.Absent))
                throw new AppException("CORRECTION_NOT_ALLOWED", "Đăng ký này không có kết quả để điều chỉnh.");
            if (target.LegacyHoursOnly || target.Activity.CreditSessions is not { } maximum)
                throw new AppException("CORRECTION_NOT_ALLOWED", "Đợt cũ lưu theo giờ: cần cài số buổi trước.");
            if (input.Sessions!.Value > maximum)
                throw AppException.Invalid(new() { ["sessions"] = [$"Số buổi tối đa của đợt là {maximum}."] });
            if (target.Attendance == input.Attendance && target.Sessions == input.Sessions.Value)
                throw new AppException("CORRECTION_NO_CHANGE", "Kết quả mới giống kết quả hiện tại.");
            if (await repository.HasPendingAsync(registrationId, token)) throw Pending();

            var correction = new AttendanceCorrection
            {
                ActivityId = activityId, RegistrationId = registrationId, StudentId = target.Registration.StudentId,
                NewAttendance = input.Attendance!.Value, OldSessions = target.Sessions, NewSessions = input.Sessions.Value,
                Reason = reason, Status = CorrectionStatus.Pending, CreatedBy = adminId, CreatedAt = now
            };
            await repository.AddAsync(correction, token);
            await repository.FlushAsync(token);
            var created = await repository.DescribeAsync(correction.Id, token);
            if (notifications is not null)
                await notifications.NotifyOtherAdminsAsync(adminId, NotificationType.CorrectionSubmitted,
                    "Có phiếu điều chỉnh chờ duyệt",
                    $"{created.CreatedByName} lập phiếu cho {created.StudentCode} · {created.FullName}, đợt \"{created.ActivityTitle}\".",
                    "correction", correction.Id, token);
            return created;
        }, ct);
    }

    public Task<CorrectionDto> ApproveAsync(Guid adminId, Guid correctionId, CancellationToken ct) =>
        transaction.RunAsync(async token =>
        {
            var correction = await LockAndFindAsync(correctionId, token);
            if (correction.CreatedBy == adminId) throw SelfDecision();
            if (correction.Status == CorrectionStatus.Approved)
                return await repository.DescribeAsync(correctionId, token) with { Unchanged = true };
            EnsurePending(correction);
            var target = await RequireTargetAsync(correction.ActivityId, correction.RegistrationId, token);
            var delta = correction.NewSessions - target.Sessions;
            var before = (await results.GetTotalsAsync(correction.StudentId, token)).TotalRecognizedSessions;
            var certificate = await completion.FindCertificateAsync(correction.StudentId, token);
            var required = (await completion.FindReductionAsync(correction.StudentId, token))?.RequiredSessions
                ?? progress.DemoRequiredSessions;
            if (delta < 0 && certificate is not null && before + delta < (required ?? certificate.RequiredSessions))
                throw certificate.CollectedAt is null
                    ? new AppException("CERTIFICATE_MUST_BE_REVOKED", "Hãy thu hồi giấy xác nhận trước khi duyệt phiếu trừ buổi.")
                    : new AppException("CERTIFICATE_COLLECTED", "Sinh viên đã nhận giấy, chưa duyệt trừ buổi được. Cần nhóm quyết định cách xử lý.");

            var now = clock.GetUtcNow();
            correction.Status = CorrectionStatus.Approved;
            correction.DecidedBy = adminId;
            correction.DecidedAt = now;
            target.Registration.Status = correction.NewAttendance == AttendanceStatus.Present
                ? RegistrationStatus.Completed : RegistrationStatus.Absent;
            if (delta != 0)
                await repository.AddCreditAsync(new SessionCreditEntry
                {
                    StudentId = correction.StudentId, Sessions = delta, SourceKind = CreditSourceKind.Adjustment,
                    SourceId = correction.Id, RecordedBy = adminId, RecordedAt = now
                }, token);
            await repository.FlushAsync(token);

            if (notifications is not null)
            {
                await notifications.NotifyStudentsAsync([correction.StudentId], NotificationType.ResultCorrected,
                    "Kết quả lao động đã được điều chỉnh",
                    $"Đợt \"{target.Activity.Title}\": số buổi từ {target.Sessions:0.##} thành {correction.NewSessions:0.##}. Lý do: {correction.Reason}",
                    "activity", correction.ActivityId, token);
                if (certificate is null && required is int goal && before < goal && before + delta >= goal)
                {
                    await notifications.NotifyStudentsAsync([correction.StudentId], NotificationType.CertificateEligible,
                        "Đủ điều kiện cấp giấy xác nhận", "Bạn đã đủ số buổi lao động và đang chờ cấp giấy xác nhận.",
                        "completion", correction.StudentId, token);
                    await notifications.NotifyAdminsAsync(NotificationType.StudentCertificateEligible,
                        "Sinh viên đủ điều kiện cấp giấy", "Có sinh viên đủ số buổi sau khi duyệt phiếu điều chỉnh.",
                        "student", correction.StudentId, token);
                }
            }
            return await repository.DescribeAsync(correctionId, token);
        }, ct);

    public Task<CorrectionDto> RejectAsync(Guid adminId, Guid correctionId, CorrectionDecisionInput input, CancellationToken ct)
    {
        var validation = new InputValidation();
        var reason = validation.Required(input.Reason, 500, "reason");
        validation.Check();
        return transaction.RunAsync(async token =>
        {
            var correction = await LockAndFindAsync(correctionId, token);
            if (correction.CreatedBy == adminId) throw SelfDecision();
            EnsurePending(correction);
            correction.Status = CorrectionStatus.Rejected;
            correction.DecidedBy = adminId;
            correction.DecidedAt = clock.GetUtcNow();
            correction.DecisionReason = reason;
            await repository.FlushAsync(token);
            return await repository.DescribeAsync(correctionId, token);
        }, ct);
    }

    public Task<CorrectionDto> CancelAsync(Guid adminId, Guid correctionId, CancellationToken ct) =>
        transaction.RunAsync(async token =>
        {
            var correction = await LockAndFindAsync(correctionId, token);
            if (correction.CreatedBy != adminId) throw AppException.Forbidden();
            EnsurePending(correction);
            correction.Status = CorrectionStatus.Cancelled;
            correction.DecidedBy = adminId;
            correction.DecidedAt = clock.GetUtcNow();
            await repository.FlushAsync(token);
            return await repository.DescribeAsync(correctionId, token);
        }, ct);

    // The student lock is taken before the slip is loaded, so a concurrent decision is seen.
    private async Task<AttendanceCorrection> LockAndFindAsync(Guid correctionId, CancellationToken ct)
    {
        var studentId = await repository.FindStudentIdAsync(correctionId, ct) ?? throw NotFound();
        await LockAsync(studentId, ct);
        return await repository.FindAsync(correctionId, ct) ?? throw NotFound();
    }

    private async Task<CorrectionTarget> RequireTargetAsync(Guid activityId, Guid registrationId, CancellationToken ct) =>
        await repository.FindTargetAsync(activityId, registrationId, ct)
            ?? throw AppException.Missing("REGISTRATION_NOT_FOUND", "Không tìm thấy đăng ký.");

    private async Task LockAsync(Guid studentId, CancellationToken ct)
    {
        if (!await completion.LockStudentAsync(studentId, ct))
            throw AppException.Missing("STUDENT_NOT_FOUND", "Không tìm thấy sinh viên.");
    }

    private static void EnsurePending(AttendanceCorrection correction)
    {
        if (correction.Status != CorrectionStatus.Pending)
            throw new AppException("CORRECTION_DECIDED", "Phiếu đã được xử lý.");
    }

    private static AppException NotFound() => AppException.Missing("CORRECTION_NOT_FOUND", "Không tìm thấy phiếu điều chỉnh.");
    private static AppException Pending() => new("CORRECTION_PENDING", "Đăng ký này đang có một phiếu chờ duyệt.");
    private static AppException SelfDecision() => new("CORRECTION_SELF_DECISION", "Người lập phiếu không được tự duyệt hoặc từ chối.", 403);
}
