using System.Net.Mail;
using StudentLabor.Domain;

namespace StudentLabor.Application.Features.Identity;

public sealed record SignupInput(string? StudentCode, string? FullName, string? ClassName, string? Faculty,
    string? Email, string? Password);
public sealed record SignupDto(Guid Id, string StudentCode, string FullName, string ClassName, string Faculty,
    string Email, DateTimeOffset SubmittedAt);

public interface ISignupRepository
{
    Task SubmitAsync(StudentSignup signup, CancellationToken ct);
    Task<Page<SignupDto>> ListAsync(int page, CancellationToken ct);
    Task<StudentSignup?> FindAsync(Guid id, CancellationToken ct);
    Task ApproveAsync(StudentSignup signup, UserAccount account, Student student, CancellationToken ct);
    Task RejectAsync(StudentSignup signup, CancellationToken ct);
}

public sealed class SignupService(ISignupRepository repository, IPasswordAdapter passwords, TimeProvider clock)
{
    public async Task RegisterAsync(SignupInput input, CancellationToken ct)
    {
        var validation = new InputValidation();
        var email = validation.Required(input.Email, 254, "email").ToLowerInvariant();
        if (!MailAddress.TryCreate(email, out var parsed) || parsed.Address != email || !parsed.Host.Contains('.') ||
            email.Any(char.IsWhiteSpace) || email.Any(char.IsControl))
            validation.Add("email", "Nhập địa chỉ email hợp lệ.");
        var code = validation.Required(input.StudentCode, 40, "studentCode").ToUpperInvariant();
        if (code.Length > 0 && (!char.IsAsciiLetterOrDigit(code[0]) ||
            code.Any(c => !char.IsAsciiLetterOrDigit(c) && c is not '-' and not '_')))
            validation.Add("studentCode", "Mã sinh viên bắt đầu bằng chữ hoặc số, chỉ gồm chữ không dấu, số, dấu - và _.");
        var name = validation.Required(input.FullName, 150, "fullName");
        var className = validation.Required(input.ClassName, 100, "className");
        var faculty = validation.Required(input.Faculty, 120, "faculty");
        if (string.IsNullOrWhiteSpace(input.Password) || input.Password.Length is < 12 or > 256)
            validation.Add("password", "Mật khẩu phải có từ 12 đến 256 ký tự.");
        validation.Check();

        var now = clock.GetUtcNow();
        var account = new UserAccount { Username = code.ToLowerInvariant(), Role = UserRole.Student,
            PasswordHash = "", CreatedAt = now };
        await repository.SubmitAsync(new StudentSignup
        {
            Id = account.Id, StudentCode = code, FullName = name, ClassName = className, Faculty = faculty,
            Email = email, SubmittedAt = now, PasswordHash = passwords.Hash(account, input.Password!)
        }, ct);
    }

    public Task<Page<SignupDto>> ListAsync(int page, CancellationToken ct) => repository.ListAsync(page, ct);

    public async Task ApproveAsync(Guid id, CancellationToken ct)
    {
        var signup = await RequireAsync(id, ct);
        var now = clock.GetUtcNow();
        var account = new UserAccount
        {
            Id = signup.Id, Username = signup.StudentCode.ToLowerInvariant(), Role = UserRole.Student,
            PasswordHash = signup.PasswordHash, CreatedAt = now
        };
        var student = new Student
        {
            UserId = account.Id, StudentCode = signup.StudentCode, FullName = signup.FullName,
            ClassName = signup.ClassName, Faculty = signup.Faculty, CreatedAt = now, UpdatedAt = now
        };
        await repository.ApproveAsync(signup, account, student, ct);
    }

    public async Task RejectAsync(Guid id, CancellationToken ct) =>
        await repository.RejectAsync(await RequireAsync(id, ct), ct);

    private async Task<StudentSignup> RequireAsync(Guid id, CancellationToken ct) =>
        await repository.FindAsync(id, ct) ?? throw AppException.Missing("SIGNUP_NOT_FOUND", "Yêu cầu không còn trong danh sách chờ.");
}
