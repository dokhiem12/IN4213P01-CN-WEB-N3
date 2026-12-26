using System.Security.Cryptography;
using System.Text;
using StudentLabor.Application.Features.Notifications;
using StudentLabor.Domain;

namespace StudentLabor.Application.Features.Identity;

public sealed record ForgotPasswordInput(string? StudentCode);
public sealed record ResetPasswordInput(string? StudentCode, string? Code, string? NewPassword);
public sealed record PasswordResetRow(Guid Id, Guid StudentId, string StudentCode, string FullName, string ClassName,
    DateTimeOffset SubmittedAt, DateTimeOffset? ExpiresAt, bool IsActive);
public sealed record IssuedCode(string Code, DateTimeOffset ExpiresAt);

public interface IPasswordResetRepository
{
    Task<bool> RequestAsync(string studentCode, DateTimeOffset now, CancellationToken ct);
    Task<Page<PasswordResetRow>> ListAsync(int page, DateTimeOffset now, CancellationToken ct);
    Task<PasswordResetRequest?> FindAsync(Guid id, CancellationToken ct);
    Task<(PasswordResetRequest Request, UserAccount Account)?> FindStudentRequestAsync(string studentCode, CancellationToken ct);
    Task SaveAsync(PasswordResetRequest request, bool remove, CancellationToken ct);
    Task<bool> IsCurrentSessionAsync(Guid userId, int version, CancellationToken ct);
}

public sealed class PasswordResetService(IPasswordResetRepository repository, IPasswordAdapter passwords, TimeProvider clock,
    NotificationService? notifications = null, IEmailOtpRepository? emailOtps = null)
{
    public Task<bool> IsCurrentSessionAsync(Guid userId, int version, CancellationToken ct) =>
        repository.IsCurrentSessionAsync(userId, version, ct);

    public async Task RequestAsync(ForgotPasswordInput input, CancellationToken ct)
    {
        var code = StudentCode(input.StudentCode);
        var created = await repository.RequestAsync(code, clock.GetUtcNow(), ct);
        if (created && notifications is not null)
        {
            await notifications.NotifyAdminsAsync(
                NotificationType.PasswordResetRequested,
                "Yêu cầu khôi phục mật khẩu",
                $"Sinh viên {code} vừa gửi yêu cầu cấp mã khôi phục mật khẩu.",
                "password-reset",
                null,
                ct);
        }
    }

    public Task<Page<PasswordResetRow>> ListAsync(int page, CancellationToken ct) =>
        repository.ListAsync(page, clock.GetUtcNow(), ct);

    public async Task<IssuedCode> IssueAsync(Guid adminId, Guid id, CancellationToken ct)
    {
        var request = await RequireAsync(id, ct);
        var now = clock.GetUtcNow();
        if (request.IsActive(now))
            throw new AppException("RESET_ALREADY_ISSUED", "Mã đã được cấp và còn hiệu lực.");
        var code = Convert.ToHexString(RandomNumberGenerator.GetBytes(16));
        var expiresAt = now.AddMinutes(15);
        request.Issue(adminId, Convert.ToHexString(Digest(code)), expiresAt);
        if (emailOtps is not null)
            await emailOtps.RevokeActiveForStudentAsync(request.StudentId, now, ct);
        await repository.SaveAsync(request, false, ct);
        return new(code, expiresAt);
    }

    public async Task CancelAsync(Guid id, CancellationToken ct) =>
        await repository.SaveAsync(await RequireAsync(id, ct), true, ct);

    public async Task ResetAsync(ResetPasswordInput input, CancellationToken ct)
    {
        var studentCode = StudentCode(input.StudentCode);
        var password = input.NewPassword;
        if (PasswordRules.Validate(password, studentCode) is { } basicError)
            throw AppException.Invalid(new() { ["newPassword"] = [basicError] });

        var code = input.Code?.Trim().ToUpperInvariant();
        if (code is not { Length: 32 } || !code.All(char.IsAsciiHexDigit)) throw InvalidCode();
        var (request, account) = await repository.FindStudentRequestAsync(studentCode, ct) ?? throw InvalidCode();
        var now = clock.GetUtcNow();
        if (!request.IsActive(now) ||
            !CryptographicOperations.FixedTimeEquals(Convert.FromHexString(request.CodeHash!), Digest(code)))
            throw InvalidCode();

        if (PasswordRules.Validate(password, studentCode, account.Username) is { } accountError)
            throw AppException.Invalid(new() { ["newPassword"] = [accountError] });

        account.PasswordHash = passwords.Hash(account, password!);
        account.SessionVersion++;
        if (emailOtps is not null)
            await emailOtps.RevokeActiveForStudentAsync(request.StudentId, now, ct);
        await repository.SaveAsync(request, true, ct);
    }

    private async Task<PasswordResetRequest> RequireAsync(Guid id, CancellationToken ct) =>
        await repository.FindAsync(id, ct) ?? throw AppException.Missing("RESET_NOT_FOUND", "Yêu cầu không còn trong danh sách.");

    private static string StudentCode(string? value)
    {
        var validation = new InputValidation();
        var code = validation.Required(value, 40, "studentCode").ToUpperInvariant();
        if (code.Any(char.IsControl)) validation.Add("studentCode", "Mã sinh viên không hợp lệ.");
        validation.Check();
        return code;
    }

    private static byte[] Digest(string code) => SHA256.HashData(Encoding.ASCII.GetBytes(code));
    private static AppException InvalidCode() => new("INVALID_RESET_CODE", "Mã sinh viên hoặc mã khôi phục không đúng, hoặc mã đã hết hạn.", 400);
}
