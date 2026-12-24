using System.Net.Mail;
using StudentLabor.Domain;

namespace StudentLabor.Application.Features.Identity;

public sealed record LoginInput(string? Username, string? Password);
public sealed record ChangePasswordInput(string? CurrentPassword, string? NewPassword);
public sealed record AccountDto(Guid Id, string Username, UserRole Role);
public sealed record LoginDto(string AccessToken, DateTimeOffset ExpiresAt, AccountDto Account);
public sealed record StudentInput(string? StudentCode, string? FullName, string? ClassName, string? Faculty,
    string? Username, string? InitialPassword, string? Major = null, string? Cohort = null,
    string? SchoolEmail = null, string? Phone = null, StudentGender? Gender = null);
public sealed record StudentUpdate(string? FullName, string? ClassName, string? Faculty,
    string? Major = null, string? Cohort = null, string? SchoolEmail = null, string? Phone = null,
    StudentGender? Gender = null, bool ClearGender = false);
public sealed record StudentDto(Guid Id, string StudentCode, string FullName, string ClassName,
    string Faculty, decimal TotalRecognizedHours, decimal TotalRecognizedSessions, string? Major = null,
    string? Cohort = null, string? SchoolEmail = null, string? Phone = null, string? Username = null,
    DateTimeOffset? CreatedAt = null, DateTimeOffset? UpdatedAt = null, int? CompletedCount = null,
    bool IsClassRepresentative = false, StudentGender? Gender = null);

public interface IIdentityRepository
{
    Task<UserAccount?> FindAccountAsync(string username, CancellationToken ct);
    Task<UserAccount?> FindAccountAsync(Guid id, CancellationToken ct);
    Task<UserAccount?> FindTrackedAccountAsync(Guid id, CancellationToken ct);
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

public interface ILoginAttemptGuard
{
    void EnsureAllowed(string username, DateTimeOffset now);
    void RecordFailure(string username, DateTimeOffset now);
    void RecordSuccess(string username);
}

public sealed class IdentityService(IIdentityRepository repository, ILaborResultsReader results,
    IPasswordAdapter passwords, ITokenIssuer tokens, TimeProvider clock, ILoginAttemptGuard? attemptGuard = null)
{
    public async Task<LoginDto> LoginAsync(LoginInput input, CancellationToken ct)
    {
        var validation = new InputValidation();
        var username = validation.Required(input.Username, 100, "username").ToLowerInvariant();
        if (string.IsNullOrWhiteSpace(input.Password) || input.Password.Length > 256)
            validation.Add("password", "Nhập mật khẩu hợp lệ.");
        validation.Check();

        var now = clock.GetUtcNow();
        attemptGuard?.EnsureAllowed(username, now);

        var account = await repository.FindAccountAsync(username, ct);
        if (!passwords.Verify(account, input.Password!) || account is null)
        {
            attemptGuard?.RecordFailure(username, now);
            throw new AppException("INVALID_CREDENTIALS", "Tên đăng nhập hoặc mật khẩu không đúng.", 401);
        }

        await ValidateAccountAsync(account, ct);
        attemptGuard?.RecordSuccess(username);
        return tokens.Issue(account);
    }

    public async Task<AccountDto> MeAsync(Guid userId, CancellationToken ct)
    {
        var account = await repository.FindAccountAsync(userId, ct)
            ?? throw new AppException("UNAUTHENTICATED", "Phiên đăng nhập không hợp lệ.", 401);
        await ValidateAccountAsync(account, ct);
        return new(account.Id, account.Username, account.Role);
    }

    public async Task<LoginDto> ChangePasswordAsync(Guid userId, ChangePasswordInput input, CancellationToken ct)
    {
        var validation = new InputValidation();
        if (string.IsNullOrWhiteSpace(input.CurrentPassword) || input.CurrentPassword.Length > 256)
            validation.Add("currentPassword", "Nhập mật khẩu hiện tại hợp lệ.");
        if (string.IsNullOrWhiteSpace(input.NewPassword) || !IsValidChangedPassword(input.NewPassword))
            validation.Add("newPassword", "Mật khẩu mới phải có từ 8 đến 256 ký tự, gồm chữ hoa, chữ thường và số.");
        else if (input.NewPassword == input.CurrentPassword)
            validation.Add("newPassword", "Mật khẩu mới phải khác mật khẩu hiện tại.");
        validation.Check();

        var account = await repository.FindTrackedAccountAsync(userId, ct)
            ?? throw new AppException("UNAUTHENTICATED", "Phiên đăng nhập không hợp lệ.", 401);
        await ValidateAccountAsync(account, ct);
        if (!passwords.Verify(account, input.CurrentPassword!))
            throw new AppException("INVALID_CURRENT_PASSWORD", "Mật khẩu hiện tại không đúng.", 400,
                new Dictionary<string, string[]> { ["currentPassword"] = ["Mật khẩu hiện tại không đúng."] });

        account.PasswordHash = passwords.Hash(account, input.NewPassword!);
        account.SessionVersion++;
        await repository.SaveStudentAsync(ct);
        return tokens.Issue(account);
    }

    private static bool IsValidChangedPassword(string password) =>
        password.Length is >= 8 and <= 256 &&
        password.Any(char.IsUpper) &&
        password.Any(char.IsLower) &&
        password.Any(char.IsDigit);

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
        if (input.Gender is { } gender && !Enum.IsDefined(gender))
            validation.Add("gender", "Chọn giới tính hợp lệ.");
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
            Gender = input.Gender,
            CreatedAt = now,
            UpdatedAt = now
        };
        ApplyDetails(student, input.Major, input.Cohort, input.SchoolEmail, input.Phone);
        await repository.AddStudentAsync(account, student, ct);
        return Describe(student, username, new LaborTotals(0, 0, 0));
    }

    public async Task<StudentDto> UpdateAsync(Guid id, StudentUpdate input, CancellationToken ct)
    {
        var validation = new InputValidation();
        var name = validation.Required(input.FullName, 150, "fullName");
        var className = validation.Required(input.ClassName, 100, "className");
        var faculty = validation.Required(input.Faculty, 120, "faculty");
        if (input.Gender is { } gender && !Enum.IsDefined(gender))
            validation.Add("gender", "Chọn giới tính hợp lệ.");
        validation.Check();

        var student = await RequireByIdAsync(id, ct);
        ApplyDetails(student, input.Major, input.Cohort, input.SchoolEmail, input.Phone);
        // The representative role belongs to one class; moving to another class ends it.
        if (student.ClassName != className) student.IsClassRepresentative = false;
        student.FullName = name;
        student.ClassName = className;
        student.Faculty = faculty;
        if (input.ClearGender) student.Gender = null;
        else if (input.Gender.HasValue) student.Gender = input.Gender;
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
        var account = await repository.FindAccountAsync(student.UserId, ct);
        return Describe(student, account?.Username, totals);
    }

    private static StudentDto Describe(Student student, string? username, LaborTotals totals) =>
        new(student.Id, student.StudentCode, student.FullName, student.ClassName,
            student.Faculty, totals.TotalRecognizedHours, totals.TotalRecognizedSessions, student.Major, student.Cohort,
            student.SchoolEmail, student.Phone, username, student.CreatedAt, student.UpdatedAt, totals.CompletedCount,
            student.IsClassRepresentative, student.Gender);

    private static void ApplyDetails(Student student, string? major, string? cohort, string? email, string? phone)
    {
        var validation = new InputValidation();
        string? Optional(string? value, int length, string field)
        {
            if (string.IsNullOrWhiteSpace(value)) return null;
            if (value.Any(char.IsControl)) validation.Add(field, "Nội dung chứa ký tự không hợp lệ.");
            return validation.Required(value, length, field);
        }

        // Clients predating these fields omit them. An explicit blank clears a saved value.
        var schoolEmail = Optional(email ?? student.SchoolEmail, 254, "schoolEmail");
        var phoneNumber = Optional(phone ?? student.Phone, 24, "phone");
        var academicMajor = Optional(major ?? student.Major, 150, "major");
        var academicCohort = Optional(cohort ?? student.Cohort, 40, "cohort");
        if (schoolEmail is not null && (!MailAddress.TryCreate(schoolEmail, out var parsed) ||
            parsed.Address != schoolEmail || !parsed.Host.Contains('.') || schoolEmail.Any(char.IsWhiteSpace)))
            validation.Add("schoolEmail", "Nhập địa chỉ email hợp lệ.");
        if (phoneNumber is not null && (phoneNumber.Count(char.IsAsciiDigit) is < 8 or > 15 ||
            phoneNumber.TrimStart('+').Any(c => !char.IsAsciiDigit(c) && c is not (' ' or '-' or '.')) ||
            phoneNumber.StartsWith("++", StringComparison.Ordinal)))
            validation.Add("phone", "Nhập từ 8 đến 15 chữ số, có thể thêm dấu + ở đầu, dấu cách, dấu chấm hoặc gạch ngang.");
        validation.Check();
        student.Major = academicMajor;
        student.Cohort = academicCohort;
        student.SchoolEmail = schoolEmail;
        student.Phone = phoneNumber;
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
