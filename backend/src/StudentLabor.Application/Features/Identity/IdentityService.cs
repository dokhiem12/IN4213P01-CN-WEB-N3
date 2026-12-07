using StudentLabor.Domain;

namespace StudentLabor.Application.Features.Identity;

public sealed record LoginInput(string? Username, string? Password);
public sealed record AccountDto(Guid Id, string Username, UserRole Role);
public sealed record LoginDto(string AccessToken, DateTimeOffset ExpiresAt, AccountDto Account);
public sealed record StudentInput(string? StudentCode, string? FullName, string? ClassName, string? Faculty,
    string? Username, string? InitialPassword);
public sealed record StudentUpdate(string? FullName, string? ClassName, string? Faculty);
public sealed record StudentDto(Guid Id, string StudentCode, string FullName, string ClassName,
    string Faculty, decimal TotalRecognizedHours, decimal TotalRecognizedSessions);

public interface IIdentityRepository
{
    Task<UserAccount?> FindAccountAsync(string username, CancellationToken ct);
    Task<UserAccount?> FindAccountAsync(Guid id, CancellationToken ct);
    Task<Student?> FindStudentByUserAsync(Guid userId, CancellationToken ct);
    Task<Student?> FindStudentAsync(Guid id, CancellationToken ct);
    Task<Page<StudentDto>> ListStudentsAsync(string? search, int page, CancellationToken ct);
    Task AddStudentAsync(UserAccount account, Student student, CancellationToken ct);
    Task SaveStudentAsync(CancellationToken ct);
}

public interface IPasswordAdapter
{
    string Hash(UserAccount account, string password);
    bool Verify(UserAccount? account, string password);
}

public interface ITokenIssuer
{
    LoginDto Issue(UserAccount account);
}

public sealed class IdentityService(IIdentityRepository repository, ILaborResultsReader results,
    IPasswordAdapter passwords, ITokenIssuer tokens, TimeProvider clock)
{
    public async Task<LoginDto> LoginAsync(LoginInput input, CancellationToken ct)
    {
        var validation = new InputValidation();
        var username = validation.Required(input.Username, 100, "username").ToLowerInvariant();
        if (string.IsNullOrWhiteSpace(input.Password) || input.Password.Length > 256)
            validation.Add("password", "Nhập mật khẩu hợp lệ.");
        validation.Check();

        var account = await repository.FindAccountAsync(username, ct);
        if (!passwords.Verify(account, input.Password!) || account is null)
            throw new AppException("INVALID_CREDENTIALS", "Tên đăng nhập hoặc mật khẩu không đúng.", 401);

        await ValidateAccountAsync(account, ct);
        return tokens.Issue(account);
    }

    public async Task<AccountDto> MeAsync(Guid userId, CancellationToken ct)
    {
        var account = await repository.FindAccountAsync(userId, ct)
            ?? throw new AppException("UNAUTHENTICATED", "Phiên đăng nhập không hợp lệ.", 401);
        await ValidateAccountAsync(account, ct);
        return new(account.Id, account.Username, account.Role);
    }

    public async Task<Student> RequireStudentAsync(Guid userId, CancellationToken ct) =>
        await repository.FindStudentByUserAsync(userId, ct) ?? throw AppException.Forbidden();

    public Task<Page<StudentDto>> ListAsync(string? search, int page, CancellationToken ct) =>
        repository.ListStudentsAsync(search?.Trim(), page, ct);

    public async Task<StudentDto> FindAsync(Guid id, CancellationToken ct) =>
        await ToDtoAsync(await RequireByIdAsync(id, ct), ct);

    public async Task<StudentDto> MyProfileAsync(Guid userId, CancellationToken ct) =>
        await ToDtoAsync(await RequireStudentAsync(userId, ct), ct);

    public async Task<StudentDto> CreateAsync(StudentInput input, CancellationToken ct)
    {
        var validation = new InputValidation();
        var code = validation.Required(input.StudentCode, 40, "studentCode").ToUpperInvariant();
        var username = validation.Required(input.Username, 100, "username").ToLowerInvariant();
        var name = validation.Required(input.FullName, 150, "fullName");
        var className = validation.Required(input.ClassName, 100, "className");
        var faculty = validation.Required(input.Faculty, 120, "faculty");
        if (string.IsNullOrWhiteSpace(input.InitialPassword) || input.InitialPassword.Length is < 12 or > 256)
            validation.Add("initialPassword", "Mật khẩu phải có từ 12 đến 256 ký tự.");
        validation.Check();

        var now = clock.GetUtcNow();
        var account = new UserAccount { Username = username, PasswordHash = "", Role = UserRole.Student, CreatedAt = now };
        account.PasswordHash = passwords.Hash(account, input.InitialPassword!);
        var student = new Student
        {
            UserId = account.Id,
            StudentCode = code,
            FullName = name,
            ClassName = className,
            Faculty = faculty,
            CreatedAt = now,
            UpdatedAt = now
        };
        await repository.AddStudentAsync(account, student, ct);
        return new(student.Id, code, name, className, faculty, 0, 0);
    }

    public async Task<StudentDto> UpdateAsync(Guid id, StudentUpdate input, CancellationToken ct)
    {
        var validation = new InputValidation();
        var name = validation.Required(input.FullName, 150, "fullName");
        var className = validation.Required(input.ClassName, 100, "className");
        var faculty = validation.Required(input.Faculty, 120, "faculty");
        validation.Check();

        var student = await RequireByIdAsync(id, ct);
        student.FullName = name;
        student.ClassName = className;
        student.Faculty = faculty;
        student.UpdatedAt = clock.GetUtcNow();
        await repository.SaveStudentAsync(ct);
        return await ToDtoAsync(student, ct);
    }

    private async Task<Student> RequireByIdAsync(Guid id, CancellationToken ct) =>
        await repository.FindStudentAsync(id, ct)
            ?? throw AppException.Missing("STUDENT_NOT_FOUND", "Không tìm thấy sinh viên.");

    private async Task<StudentDto> ToDtoAsync(Student student, CancellationToken ct)
    {
        var totals = await results.GetTotalsAsync(student.Id, ct);
        return new(student.Id, student.StudentCode, student.FullName, student.ClassName,
            student.Faculty, totals.TotalRecognizedHours, totals.TotalRecognizedSessions);
    }

    private async Task ValidateAccountAsync(UserAccount account, CancellationToken ct)
    {
        if (!Enum.IsDefined(account.Role)) throw AppException.Forbidden();
        if (account.Role == UserRole.Student) await RequireStudentAsync(account.Id, ct);
    }
}

public sealed record LaborTotals(decimal TotalRecognizedHours, int CompletedCount, decimal TotalRecognizedSessions);

public interface ILaborResultsReader
{
    Task<LaborTotals> GetTotalsAsync(Guid studentId, CancellationToken ct);
}
