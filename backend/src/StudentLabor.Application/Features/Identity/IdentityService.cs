using System.Net.Mail;
using StudentLabor.Application.Features.Activities;
using StudentLabor.Application.Features.Catalog;
using StudentLabor.Domain;

namespace StudentLabor.Application.Features.Identity;

public sealed record LoginInput(string? Username, string? Password);
public sealed record ChangePasswordInput(string? CurrentPassword, string? NewPassword);
public sealed record AccountDto(Guid Id, string Username, UserRole Role, string? FullName = null);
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
    bool IsClassRepresentative = false, StudentGender? Gender = null, DateTimeOffset? SchoolEmailVerifiedAt = null,
    DateTimeOffset? LockedAt = null, string? LockReason = null);
public sealed record LockStudentInput(string? Reason);

public sealed record StudentReferenceUsage(
    int Registrations,
    int SessionCredits,
    int Reductions,
    int Certificates,
    int Feedback,
    int Corrections,
    int ClassRequests,
    int PasswordRecovery,
    int Notifications,
    int AiActivity,
    int StaffAuditRefs)
{
    public bool IsUnused =>
        Registrations == 0 &&
        SessionCredits == 0 &&
        Reductions == 0 &&
        Certificates == 0 &&
        Feedback == 0 &&
        Corrections == 0 &&
        ClassRequests == 0 &&
        PasswordRecovery == 0 &&
        Notifications == 0 &&
        AiActivity == 0 &&
        StaffAuditRefs == 0;
}

public interface IIdentityRepository
{
    Task<UserAccount?> FindAccountAsync(string username, CancellationToken ct);
    Task<UserAccount?> FindAccountAsync(Guid id, CancellationToken ct);
    Task<UserAccount?> FindTrackedAccountAsync(Guid id, CancellationToken ct);
    Task<Student?> FindStudentByUserAsync(Guid userId, CancellationToken ct);
    Task<Student?> FindStudentAsync(Guid id, CancellationToken ct);
    Task<Page<StudentDto>> ListStudentsAsync(string? search, int page, CancellationToken ct,
        string? faculty = null, string? className = null);
    Task AddStudentAsync(UserAccount account, Student student, CancellationToken ct);
    Task SaveStudentAsync(CancellationToken ct);
    Task<StudentReferenceUsage> GetStudentUsageAsync(Guid studentId, Guid userId, CancellationToken ct);
    Task RemoveStudentAndAccountAsync(Guid studentId, Guid userId, CancellationToken ct);
}

public interface IPasswordAdapter
{
    string Hash(UserAccount account, string password);
    bool Verify(UserAccount? account, string password);
}

public interface ITokenIssuer
{
    LoginDto Issue(UserAccount account, string? fullName = null);
}

public sealed record RenewedSession(string AccessToken, DateTimeOffset ExpiresAt);

public interface ISessionRenewer
{
    /// <summary>
    /// Extends an already authenticated session. Returns null while the current token is still fresh,
    /// or once the session has reached its maximum length since the user typed the password.
    /// </summary>
    RenewedSession? TryRenew(Guid userId, UserRole role, int sessionVersion,
        DateTimeOffset signedInAt, DateTimeOffset expiresAt);
}

public interface ILoginAttemptGuard
{
    void EnsureAllowed(string username, DateTimeOffset now);
    void RecordFailure(string username, DateTimeOffset now);
    void RecordSuccess(string username);
}

public sealed class IdentityService(IIdentityRepository repository, ILaborResultsReader results,
    IPasswordAdapter passwords, ITokenIssuer tokens, TimeProvider clock,
    AcademicCatalogService? catalog = null,
    IEmailOtpRepository? emailOtps = null, PasswordRecoverySettings? recoverySettings = null,
    ILoginAttemptGuard? attemptGuard = null,
    ITransaction? transaction = null)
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
        var student = account.Role == UserRole.Student ? await repository.FindStudentByUserAsync(account.Id, ct) : null;
        return tokens.Issue(account, student?.FullName);
    }

    public async Task<AccountDto> MeAsync(Guid userId, CancellationToken ct)
    {
        var account = await repository.FindAccountAsync(userId, ct)
            ?? throw new AppException("UNAUTHENTICATED", "Phiên đăng nhập không hợp lệ.", 401);
        await ValidateAccountAsync(account, ct);
        var student = account.Role == UserRole.Student ? await repository.FindStudentByUserAsync(account.Id, ct) : null;
        return new(account.Id, account.Username, account.Role, student?.FullName);
    }

    public async Task<LoginDto> ChangePasswordAsync(Guid userId, ChangePasswordInput input, CancellationToken ct)
    {
        var validation = new InputValidation();
        if (string.IsNullOrWhiteSpace(input.CurrentPassword) || input.CurrentPassword.Length > 256)
            validation.Add("currentPassword", "Nhập mật khẩu hiện tại hợp lệ.");
        if (PasswordRules.Validate(input.NewPassword) is { } basicError)
            validation.Add("newPassword", basicError);
        else if (input.NewPassword == input.CurrentPassword)
            validation.Add("newPassword", "Mật khẩu mới phải khác mật khẩu hiện tại.");
        validation.Check();

        var account = await repository.FindTrackedAccountAsync(userId, ct)
            ?? throw new AppException("UNAUTHENTICATED", "Phiên đăng nhập không hợp lệ.", 401);
        await ValidateAccountAsync(account, ct);
        Student? student = account.Role == UserRole.Student ? await repository.FindStudentByUserAsync(account.Id, ct) : null;
        if (PasswordRules.Validate(input.NewPassword, student?.StudentCode, account.Username) is { } accountError)
            throw AppException.Invalid(new() { ["newPassword"] = [accountError] });
        if (!passwords.Verify(account, input.CurrentPassword!))
            throw new AppException("INVALID_CURRENT_PASSWORD", "Mật khẩu hiện tại không đúng.", 400,
                new Dictionary<string, string[]> { ["currentPassword"] = ["Mật khẩu hiện tại không đúng."] });

        account.PasswordHash = passwords.Hash(account, input.NewPassword!);
        account.SessionVersion++;
        if (emailOtps is not null && student is not null)
            await emailOtps.RevokeActiveForStudentAsync(student.Id, clock.GetUtcNow(), ct);
        await repository.SaveStudentAsync(ct);
        return tokens.Issue(account, student?.FullName);
    }

    public async Task<Student> RequireStudentAsync(Guid userId, CancellationToken ct)
    {
        var student = await repository.FindStudentByUserAsync(userId, ct) ?? throw AppException.Forbidden();
        return student.LockedAt is null
            ? student
            : throw new AppException("ACCOUNT_LOCKED", "Tài khoản đã bị khóa. Vui lòng liên hệ cán bộ phụ trách.", 403);
    }

    public Task<Page<StudentDto>> ListAsync(string? search, int page, CancellationToken ct,
        string? faculty = null, string? className = null)
    {
        var normalizedSearch = string.IsNullOrWhiteSpace(search) ? null : search.Trim();
        var normalizedFaculty = string.IsNullOrWhiteSpace(faculty) ? null : faculty.Trim();
        var normalizedClass = string.IsNullOrWhiteSpace(className) ? null : className.Trim();

        var validation = new InputValidation();
        if (normalizedSearch is not null)
        {
            if (normalizedSearch.Length > 150)
                validation.Add("search", "Tìm kiếm tối đa 150 ký tự.");
            if (normalizedSearch.Any(char.IsControl))
                validation.Add("search", "Tìm kiếm chứa ký tự không hợp lệ.");
        }
        if (normalizedFaculty is not null)
        {
            if (normalizedFaculty.Length > 120)
                validation.Add("faculty", "Tên khoa tối đa 120 ký tự.");
            if (normalizedFaculty.Any(char.IsControl))
                validation.Add("faculty", "Tên khoa chứa ký tự không hợp lệ.");
        }
        if (normalizedClass is not null)
        {
            if (normalizedClass.Length > 100)
                validation.Add("className", "Tên lớp tối đa 100 ký tự.");
            if (normalizedClass.Any(char.IsControl))
                validation.Add("className", "Tên lớp chứa ký tự không hợp lệ.");
        }
        validation.Check();

        return repository.ListStudentsAsync(normalizedSearch, page, ct, normalizedFaculty, normalizedClass);
    }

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
        if (PasswordRules.Validate(input.InitialPassword, code, username) is { } passwordError)
            validation.Add("initialPassword", passwordError);
        if (input.Gender is { } gender && !Enum.IsDefined(gender))
            validation.Add("gender", "Chọn giới tính hợp lệ.");
        validation.Check();

        if (catalog is not null)
            (faculty, className) = await catalog.RequireValidStudentPairAsync(faculty, className, ct);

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
        var facultyUnchanged = string.Equals(student.Faculty, faculty, StringComparison.OrdinalIgnoreCase);
        var classUnchanged = string.Equals(student.ClassName, className, StringComparison.OrdinalIgnoreCase);
        if (facultyUnchanged && classUnchanged)
        {
            // Preserve the student's existing (Faculty, ClassName) even if that catalog item was later deactivated.
            faculty = student.Faculty;
            className = student.ClassName;
        }
        else if (catalog is not null)
        {
            (faculty, className) = await catalog.RequireValidStudentPairAsync(faculty, className, ct);
        }

        var previousEmail = student.SchoolEmail;
        ApplyDetails(student, input.Major, input.Cohort, input.SchoolEmail, input.Phone);
        // The representative role belongs to one class; moving to another class ends it.
        if (student.ClassName != className) student.IsClassRepresentative = false;
        student.FullName = name;
        student.ClassName = className;
        student.Faculty = faculty;
        if (input.ClearGender) student.Gender = null;
        else if (input.Gender.HasValue) student.Gender = input.Gender;
        var now = clock.GetUtcNow();
        if (!string.Equals(previousEmail, student.SchoolEmail, StringComparison.OrdinalIgnoreCase))
        {
            student.SchoolEmailVerifiedAt = null;
            student.SchoolEmailVerifiedBy = null;
            if (emailOtps is not null)
                await emailOtps.RevokeActiveForStudentAsync(student.Id, now, ct);
        }
        student.UpdatedAt = now;
        await repository.SaveStudentAsync(ct);
        return await ToDtoAsync(student, ct);
    }

    public async Task<StudentDto> VerifySchoolEmailAsync(Guid studentId, Guid adminUserId, CancellationToken ct)
    {
        var student = await RequireByIdAsync(studentId, ct);
        if (string.IsNullOrWhiteSpace(student.SchoolEmail))
            throw new AppException("SCHOOL_EMAIL_REQUIRED", "Sinh viên chưa có email trường trong hồ sơ.", 400);

        if (recoverySettings is { AllowedEmailDomains.Count: > 0 } &&
            !recoverySettings.IsAllowedEmailDomain(student.SchoolEmail))
            throw new AppException("SCHOOL_EMAIL_DOMAIN_NOT_ALLOWED", "Email không thuộc tên miền trường được phép.", 400);

        if (emailOtps is not null && !await emailOtps.IsSchoolEmailUniqueAsync(student.SchoolEmail, student.Id, ct))
            throw new AppException("SCHOOL_EMAIL_DUPLICATE", "Email trường này đang được gắn với sinh viên khác.", 409);

        var now = clock.GetUtcNow();
        student.SchoolEmailVerifiedAt = now;
        student.SchoolEmailVerifiedBy = adminUserId;
        student.UpdatedAt = now;
        await repository.SaveStudentAsync(ct);
        return await ToDtoAsync(student, ct);
    }

    public async Task<StudentDto> UnverifySchoolEmailAsync(Guid studentId, CancellationToken ct)
    {
        var student = await RequireByIdAsync(studentId, ct);
        var now = clock.GetUtcNow();
        student.SchoolEmailVerifiedAt = null;
        student.SchoolEmailVerifiedBy = null;
        student.UpdatedAt = now;
        if (emailOtps is not null)
            await emailOtps.RevokeActiveForStudentAsync(student.Id, now, ct);
        await repository.SaveStudentAsync(ct);
        return await ToDtoAsync(student, ct);
    }

    public async Task<StudentDto> LockAsync(Guid id, LockStudentInput input, CancellationToken ct)
    {
        var validation = new InputValidation();
        var reason = validation.Required(input.Reason, 300, "reason");
        validation.Check();

        var student = await RequireByIdAsync(id, ct);
        if (student.LockedAt is not null)
            throw new AppException("STUDENT_ALREADY_LOCKED", "Tài khoản này đã bị khóa trước đó.");
        var account = await repository.FindTrackedAccountAsync(student.UserId, ct)
            ?? throw AppException.Missing("STUDENT_NOT_FOUND", "Không tìm thấy tài khoản của sinh viên.");

        var now = clock.GetUtcNow();
        student.LockedAt = now;
        student.LockReason = reason;
        // A class has one representative, so a locked account must not keep the role from a classmate.
        student.IsClassRepresentative = false;
        student.UpdatedAt = now;
        // Ends every session that is open right now.
        account.SessionVersion++;
        if (emailOtps is not null)
        {
            await emailOtps.RevokeActiveForStudentAsync(student.Id, now, ct);
            await emailOtps.RemoveAdminResetRequestAsync(student.Id, ct);
        }
        await repository.SaveStudentAsync(ct);
        return await ToDtoAsync(student, ct);
    }

    public async Task<StudentDto> UnlockAsync(Guid id, CancellationToken ct)
    {
        var student = await RequireByIdAsync(id, ct);
        if (student.LockedAt is null)
            throw new AppException("STUDENT_NOT_LOCKED", "Tài khoản này không bị khóa.");
        student.LockedAt = null;
        student.LockReason = null;
        student.UpdatedAt = clock.GetUtcNow();
        await repository.SaveStudentAsync(ct);
        return await ToDtoAsync(student, ct);
    }

    /// <summary>Returns "{StudentCode} · {FullName}" so the audit filter can persist it in AuditLog.Reason.</summary>
    public Task<string> DeleteAsync(Guid id, CancellationToken ct) =>
        transaction is null
            ? DeleteCoreAsync(id, ct)
            : transaction.RunAsync(token => DeleteCoreAsync(id, token), ct);

    private async Task<string> DeleteCoreAsync(Guid id, CancellationToken ct)
    {
        var student = await RequireByIdAsync(id, ct);
        var usage = await repository.GetStudentUsageAsync(student.Id, student.UserId, ct);
        if (!usage.IsUnused)
            throw new AppException("STUDENT_IN_USE", BuildInUseMessage(usage), 409);

        var deletedLabel = $"{student.StudentCode} · {student.FullName}";
        await repository.RemoveStudentAndAccountAsync(student.Id, student.UserId, ct);
        return deletedLabel;
    }

    private static string BuildInUseMessage(StudentReferenceUsage usage)
    {
        var parts = new List<string>(11);
        if (usage.Registrations > 0) parts.Add($"{usage.Registrations} đăng ký lao động");
        if (usage.SessionCredits > 0) parts.Add($"{usage.SessionCredits} ghi nhận số buổi");
        if (usage.Reductions > 0) parts.Add($"{usage.Reductions} hồ sơ/lịch sử giảm lao động");
        if (usage.Certificates > 0) parts.Add($"{usage.Certificates} giấy xác nhận");
        if (usage.Feedback > 0) parts.Add($"{usage.Feedback} góp ý");
        if (usage.Corrections > 0) parts.Add($"{usage.Corrections} phiếu điều chỉnh");
        if (usage.ClassRequests > 0) parts.Add($"{usage.ClassRequests} dữ liệu yêu cầu theo lớp");
        if (usage.PasswordRecovery > 0) parts.Add($"{usage.PasswordRecovery} yêu cầu khôi phục mật khẩu/OTP");
        if (usage.Notifications > 0) parts.Add($"{usage.Notifications} thông báo");
        if (usage.AiActivity > 0) parts.Add($"{usage.AiActivity} hội thoại/thao tác AI");
        if (usage.StaffAuditRefs > 0) parts.Add($"{usage.StaffAuditRefs} bản ghi nhật ký/tác nhân");
        return $"Không thể xóa sinh viên vì đã có dữ liệu liên quan ({string.Join(", ", parts)}). Hãy dùng chức năng \"Khóa tài khoản\" để bảo toàn lịch sử.";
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
            student.IsClassRepresentative, student.Gender, student.SchoolEmailVerifiedAt,
            student.LockedAt, student.LockReason);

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
