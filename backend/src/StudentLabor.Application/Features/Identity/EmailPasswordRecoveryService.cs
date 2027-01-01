using System.Globalization;
using System.Security.Cryptography;
using StudentLabor.Application.Features.Activities;
using StudentLabor.Domain;

namespace StudentLabor.Application.Features.Identity;

public sealed record EmailOtpRequestInput(string? StudentCode);
public sealed record EmailOtpVerifyInput(string? StudentCode, string? Otp);
public sealed record EmailOtpVerifyDto(string ResetToken, DateTimeOffset ExpiresAt);
public sealed record EmailOtpCompleteInput(string? ResetToken, string? NewPassword);

public sealed record PasswordRecoverySettings(IReadOnlyList<string> AllowedEmailDomains)
{
    public static readonly PasswordRecoverySettings Empty = new([]);

    public bool IsAllowedEmailDomain(string? email)
    {
        if (string.IsNullOrWhiteSpace(email) || AllowedEmailDomains.Count == 0)
            return false;
        var at = email.LastIndexOf('@');
        if (at <= 0 || at == email.Length - 1) return false;
        var host = email[(at + 1)..].Trim();
        return AllowedEmailDomains.Any(domain =>
            !string.IsNullOrWhiteSpace(domain) &&
            string.Equals(host, domain.Trim().TrimStart('@'), StringComparison.OrdinalIgnoreCase));
    }
}

public interface IEmailSender
{
    bool IsConfigured { get; }
    Task SendPasswordResetOtpAsync(string toEmail, string otpCode, TimeSpan validFor, CancellationToken ct);
    Task SendPasswordChangedNoticeAsync(string toEmail, CancellationToken ct);
}

public interface IOtpSecretHasher
{
    string HashOtp(Guid studentId, Guid otpRecordId, int version, string otp);
    bool VerifyOtp(Guid studentId, Guid otpRecordId, int version, string otp, string expectedHash);
    string HashResetToken(string resetToken);
}

public sealed record StudentRecoveryTarget(
    Student Student,
    UserAccount Account,
    bool EmailIsUnique,
    bool HasActiveAdminCode,
    EmailPasswordResetOtp? CurrentOtp);

public interface IEmailOtpRepository
{
    Task<StudentRecoveryTarget?> FindStudentForRecoveryAsync(string studentCode, DateTimeOffset now, CancellationToken ct);
    Task<StudentRecoveryTarget?> LockStudentForRecoveryAsync(string studentCode, DateTimeOffset now, CancellationToken ct);
    Task<StudentRecoveryTarget?> LockStudentByResetTokenHashAsync(string resetTokenHash, DateTimeOffset now, CancellationToken ct);
    Task<bool> IsSchoolEmailUniqueAsync(string schoolEmail, Guid excludeStudentId, CancellationToken ct);
    Task AddOtpAsync(EmailPasswordResetOtp otp, CancellationToken ct);
    Task RevokeActiveForStudentAsync(Guid studentId, DateTimeOffset now, CancellationToken ct);
    Task RemoveAdminResetRequestAsync(Guid studentId, CancellationToken ct);
    Task SaveChangesAsync(CancellationToken ct);
}

public sealed class EmailPasswordRecoveryService(
    IEmailOtpRepository repository,
    IPasswordAdapter passwords,
    IOtpSecretHasher hasher,
    IEmailSender emailSender,
    ITransaction transaction,
    TimeProvider clock,
    PasswordRecoverySettings settings)
{
    private const string InvalidOtpMessage =
        "Mã xác thực không đúng hoặc đã hết hạn. Vui lòng kiểm tra mã mới nhất hoặc yêu cầu mã mới.";

    public async Task RequestOtpAsync(EmailOtpRequestInput input, CancellationToken ct)
    {
        var studentCode = ValidateStudentCode(input.StudentCode);
        if (!emailSender.IsConfigured)
            throw EmailUnavailable();

        var now = clock.GetUtcNow();
        var snapshot = await repository.FindStudentForRecoveryAsync(studentCode, now, ct);
        if (!IsEligibleForEmailOtp(snapshot))
            return;

        if (snapshot!.CurrentOtp is { } existing && !existing.CanSendAt(now))
            return;

        var targetEmail = snapshot.Student.SchoolEmail!;
        var expectedVersion = snapshot.CurrentOtp?.Version ?? 0;
        var nextVersion = expectedVersion + 1;
        var otpRecordId = snapshot.CurrentOtp?.Id ?? Guid.NewGuid();
        var otpCode = RandomNumberGenerator.GetInt32(0, 1_000_000).ToString("D6", CultureInfo.InvariantCulture);

        try
        {
            await emailSender.SendPasswordResetOtpAsync(targetEmail, otpCode, EmailPasswordResetOtp.OtpTtl, ct);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            throw EmailUnavailable();
        }

        await transaction.RunAsync(async token =>
        {
            var commitNow = clock.GetUtcNow();
            var locked = await repository.LockStudentForRecoveryAsync(studentCode, commitNow, token);
            if (!IsEligibleForEmailOtp(locked) ||
                !string.Equals(locked!.Student.SchoolEmail, targetEmail, StringComparison.OrdinalIgnoreCase))
                return true;

            if (locked.CurrentOtp is null)
            {
                if (expectedVersion != 0) return true;
                var created = new EmailPasswordResetOtp { Id = otpRecordId, StudentId = locked.Student.Id };
                var hash = hasher.HashOtp(locked.Student.Id, created.Id, nextVersion, otpCode);
                created.ActivateOtp(targetEmail, hash, commitNow);
                await repository.AddOtpAsync(created, token);
                await repository.SaveChangesAsync(token);
                return true;
            }

            if (locked.CurrentOtp.Version != expectedVersion || !locked.CurrentOtp.CanSendAt(commitNow))
                return true;

            var nextHash = hasher.HashOtp(locked.Student.Id, locked.CurrentOtp.Id, nextVersion, otpCode);
            locked.CurrentOtp.ActivateOtp(targetEmail, nextHash, commitNow);
            await repository.SaveChangesAsync(token);
            return true;
        }, ct);
    }

    public async Task<EmailOtpVerifyDto> VerifyOtpAsync(EmailOtpVerifyInput input, CancellationToken ct)
    {
        var studentCode = ValidateStudentCode(input.StudentCode);
        var otp = input.Otp?.Trim() ?? "";
        if (otp.Length == 0)
            throw AppException.Invalid(new() { ["otp"] = ["Vui lòng nhập mã xác thực gồm 6 chữ số."] });
        if (otp.Length != EmailPasswordResetOtp.OtpLength || !otp.All(char.IsAsciiDigit))
            throw InvalidOtp();

        var outcome = await transaction.RunAsync<(bool Succeeded, EmailOtpVerifyDto? Payload)>(async token =>
        {
            var now = clock.GetUtcNow();
            var locked = await repository.LockStudentForRecoveryAsync(studentCode, now, token);
            if (!IsEligibleForEmailOtp(locked) || locked!.CurrentOtp is not { } record)
                return (false, null);

            if (!string.Equals(locked.Student.SchoolEmail, record.TargetEmail, StringComparison.OrdinalIgnoreCase) ||
                !record.IsOtpActive(now))
                return (false, null);

            if (!hasher.VerifyOtp(locked.Student.Id, record.Id, record.Version, otp, record.OtpHash!))
            {
                record.RecordFailedAttempt(now);
                await repository.SaveChangesAsync(token);
                return (false, null);
            }

            var resetToken = GenerateRandomToken();
            var resetTokenHash = hasher.HashResetToken(resetToken);
            record.MarkVerified(resetTokenHash, now);
            await repository.SaveChangesAsync(token);
            return (true, new EmailOtpVerifyDto(resetToken, record.ResetTokenExpiresAt!.Value));
        }, ct);

        if (!outcome.Succeeded || outcome.Payload is null)
            throw InvalidOtp();

        return outcome.Payload;
    }

    public async Task CompleteResetAsync(EmailOtpCompleteInput input, CancellationToken ct)
    {
        var resetToken = input.ResetToken?.Trim() ?? "";
        var validation = new InputValidation();
        if (resetToken.Length is 0 or > 256)
            validation.Add("resetToken", "Phiên đặt lại mật khẩu không hợp lệ.");
        if (PasswordRules.Validate(input.NewPassword) is { } basicError)
            validation.Add("newPassword", basicError);
        validation.Check();

        var resetTokenHash = hasher.HashResetToken(resetToken);

        var noticeEmail = await transaction.RunAsync<string?>(async token =>
        {
            var now = clock.GetUtcNow();
            var locked = await repository.LockStudentByResetTokenHashAsync(resetTokenHash, now, token);
            if (!IsEligibleForEmailOtp(locked) || locked!.CurrentOtp is not { } record)
                throw InvalidResetToken();

            if (!string.Equals(locked.Student.SchoolEmail, record.TargetEmail, StringComparison.OrdinalIgnoreCase) ||
                !record.IsResetTokenActive(now))
                throw InvalidResetToken();

            if (PasswordRules.Validate(input.NewPassword, locked.Student.StudentCode, locked.Account.Username) is { } accountError)
                throw AppException.Invalid(new() { ["newPassword"] = [accountError] });

            locked.Account.PasswordHash = passwords.Hash(locked.Account, input.NewPassword!);
            locked.Account.SessionVersion++;
            record.MarkUsed(now);
            await repository.RemoveAdminResetRequestAsync(locked.Student.Id, token);
            await repository.SaveChangesAsync(token);
            return locked.Student.SchoolEmail;
        }, ct);

        if (!string.IsNullOrWhiteSpace(noticeEmail) && emailSender.IsConfigured)
        {
            try
            {
                await emailSender.SendPasswordChangedNoticeAsync(noticeEmail, ct);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                // Best-effort notification after commit; never fail the 204 reset response.
            }
        }
    }

    private bool IsEligibleForEmailOtp(StudentRecoveryTarget? target) =>
        target is not null &&
        target.Account.Role == UserRole.Student &&
        target.Student.LockedAt is null &&
        !string.IsNullOrWhiteSpace(target.Student.SchoolEmail) &&
        target.Student.SchoolEmailVerifiedAt is not null &&
        target.EmailIsUnique &&
        !target.HasActiveAdminCode &&
        settings.IsAllowedEmailDomain(target.Student.SchoolEmail);

    private static string ValidateStudentCode(string? value)
    {
        var validation = new InputValidation();
        var code = validation.Required(value, 40, "studentCode").ToUpperInvariant();
        if (code.Any(char.IsControl))
            validation.Add("studentCode", "Mã sinh viên không hợp lệ.");
        validation.Check();
        return code;
    }

    private static string GenerateRandomToken() =>
        Convert.ToBase64String(RandomNumberGenerator.GetBytes(32))
            .TrimEnd('=')
            .Replace('+', '-')
            .Replace('/', '_');

    private static AppException InvalidOtp() => new("INVALID_OTP", InvalidOtpMessage, 400);

    private static AppException InvalidResetToken() =>
        new("INVALID_RESET_TOKEN", "Phiên đặt lại mật khẩu không hợp lệ hoặc đã hết hạn. Vui lòng xác thực lại.", 400);

    private static AppException EmailUnavailable() =>
        new("EMAIL_SERVICE_UNAVAILABLE", "Tạm thời chưa thể gửi email. Vui lòng thử lại sau hoặc nhờ cán bộ hỗ trợ.", 503);
}
