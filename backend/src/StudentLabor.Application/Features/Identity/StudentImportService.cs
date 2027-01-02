using System.Net.Mail;
using System.Security.Cryptography;
using StudentLabor.Application.Features.Activities;
using StudentLabor.Application.Features.Catalog;
using StudentLabor.Domain;

namespace StudentLabor.Application.Features.Identity;

public sealed record ExcelStudentRow(
    int RowNumber,
    string StudentCode,
    string FullName,
    string Faculty,
    string ClassName,
    string? Major,
    string? Cohort,
    string? Gender,
    string? SchoolEmail,
    string? Phone);

public sealed record StudentImportRowErrorDto(int RowNumber, string Field, string Reason);

public sealed record StudentImportPreviewRowDto(
    int RowNumber,
    string StudentCode,
    string Username,
    string FullName,
    string Faculty,
    string ClassName,
    string? Major,
    string? Cohort,
    StudentGender? Gender,
    string? SchoolEmail,
    string? Phone,
    bool IsValid);

public sealed record StudentImportPreviewDto(
    int TotalRows,
    int ValidRows,
    int ErrorRows,
    bool CanConfirm,
    IReadOnlyList<StudentImportPreviewRowDto> Rows,
    IReadOnlyList<StudentImportRowErrorDto> Errors);

public sealed record StudentImportCredentialDto(
    string StudentCode,
    string FullName,
    string Username,
    string InitialPassword,
    string Faculty,
    string ClassName);

public sealed record StudentImportConfirmDto(
    int CreatedCount,
    IReadOnlyList<StudentImportCredentialDto> Credentials);

public sealed record StudentImportSettings(
    string? DefaultInitialPassword = null,
    string? DefaultUsernameDomain = null);

public interface IStudentExcelCodec
{
    byte[] GenerateTemplate(IReadOnlyList<AcademicClassDto> catalogClasses);
    IReadOnlyList<ExcelStudentRow> Parse(Stream stream, int maxRows);
}

public interface IStudentImportRepository
{
    Task<HashSet<string>> FindExistingStudentCodesAsync(IReadOnlyCollection<string> studentCodes, CancellationToken ct);
    Task<HashSet<string>> FindExistingUsernamesAsync(IReadOnlyCollection<string> usernames, CancellationToken ct);
    Task AddBatchAsync(IReadOnlyList<(UserAccount Account, Student Student)> items, CancellationToken ct);
}

public sealed class StudentImportService(
    IStudentExcelCodec excelCodec,
    IStudentImportRepository repository,
    AcademicCatalogService catalog,
    IPasswordAdapter passwords,
    ITransaction transaction,
    TimeProvider clock,
    StudentImportSettings? settings = null)
{
    public const int MaxRows = 500;
    public const long MaxFileBytes = 5_242_880; // 5 MB

    public async Task<byte[]> GenerateTemplateAsync(CancellationToken ct)
    {
        var classes = await catalog.ListClassesAsync(null, ct);
        return excelCodec.GenerateTemplate(classes);
    }

    public async Task<StudentImportPreviewDto> PreviewAsync(Stream stream, CancellationToken ct)
    {
        var rawRows = excelCodec.Parse(stream, MaxRows);
        var evaluated = await ValidateRowsAsync(rawRows, ct);
        return evaluated.Preview;
    }

    public async Task<StudentImportConfirmDto> ConfirmAsync(Stream stream, CancellationToken ct)
    {
        var rawRows = excelCodec.Parse(stream, MaxRows);
        var evaluated = await ValidateRowsAsync(rawRows, ct);
        if (!evaluated.Preview.CanConfirm)
        {
            throw new AppException(
                "IMPORT_VALIDATION_FAILED",
                $"Tệp Excel còn {evaluated.Preview.ErrorRows} dòng lỗi. Vui lòng sửa toàn bộ lỗi và kiểm tra lại trước khi xác nhận.",
                400);
        }

        var configuredDefault = string.IsNullOrWhiteSpace(settings?.DefaultInitialPassword)
            ? null
            : settings!.DefaultInitialPassword.Trim();
        if (configuredDefault is not null && PasswordRules.Validate(configuredDefault) is { } defaultPasswordError)
        {
            throw new AppException(
                "INVALID_IMPORT_DEFAULT_PASSWORD",
                $"Mật khẩu mặc định cấu hình cho nhập Excel không hợp lệ: {defaultPasswordError}",
                400);
        }

        // Generate & hash initial passwords before opening DB transaction so locks stay short.
        var now = clock.GetUtcNow();
        var prepared = new List<(UserAccount Account, Student Student, string PlainPassword)>(evaluated.ValidEntries.Count);
        foreach (var entry in evaluated.ValidEntries)
        {
            var initialPassword = configuredDefault ?? GenerateInitialPassword();
            if (configuredDefault is not null &&
                PasswordRules.Validate(initialPassword, entry.StudentCode, entry.Username) is { } rowPasswordError)
            {
                throw new AppException(
                    "INVALID_IMPORT_DEFAULT_PASSWORD",
                    $"Mật khẩu mặc định cấu hình cho nhập Excel không hợp lệ với sinh viên {entry.StudentCode}: {rowPasswordError}",
                    400);
            }
            var account = new UserAccount
            {
                Username = entry.Username,
                PasswordHash = "",
                Role = UserRole.Student,
                CreatedAt = now
            };
            account.PasswordHash = passwords.Hash(account, initialPassword);
            var student = new Student
            {
                UserId = account.Id,
                StudentCode = entry.StudentCode,
                FullName = entry.FullName,
                Faculty = entry.Faculty,
                ClassName = entry.ClassName,
                Major = entry.Major,
                Cohort = entry.Cohort,
                Gender = entry.Gender,
                SchoolEmail = entry.SchoolEmail,
                Phone = entry.Phone,
                CreatedAt = now,
                UpdatedAt = now
            };
            prepared.Add((account, student, initialPassword));
        }

        var codes = prepared.Select(x => x.Student.StudentCode).ToArray();
        var usernames = prepared.Select(x => x.Account.Username).ToArray();

        await transaction.RunAsync(async token =>
        {
            // Re-check DB uniqueness inside transaction to catch concurrent creations after preview.
            var existingCodes = await repository.FindExistingStudentCodesAsync(codes, token);
            var existingUsernames = await repository.FindExistingUsernamesAsync(usernames, token);
            if (existingCodes.Count > 0 || existingUsernames.Count > 0)
            {
                throw new AppException(
                    "IMPORT_CONFLICT",
                    "Có mã sinh viên hoặc tên đăng nhập vừa được tạo trong hệ thống sau lúc xem trước. Toàn bộ lần nhập đã bị hủy.",
                    409);
            }

            await repository.AddBatchAsync(
                prepared.Select(x => (x.Account, x.Student)).ToArray(),
                token);
            return true;
        }, ct);

        var credentials = prepared.Select(x => new StudentImportCredentialDto(
            x.Student.StudentCode,
            x.Student.FullName,
            x.Account.Username,
            x.PlainPassword,
            x.Student.Faculty,
            x.Student.ClassName)).ToArray();

        return new StudentImportConfirmDto(credentials.Length, credentials);
    }

    private sealed record ValidatedEntry(
        int RowNumber,
        string StudentCode,
        string Username,
        string FullName,
        string Faculty,
        string ClassName,
        string? Major,
        string? Cohort,
        StudentGender? Gender,
        string? SchoolEmail,
        string? Phone);

    private async Task<(StudentImportPreviewDto Preview, List<ValidatedEntry> ValidEntries)> ValidateRowsAsync(
        IReadOnlyList<ExcelStudentRow> rawRows, CancellationToken ct)
    {
        var faculties = await catalog.ListFacultiesAsync(ct);
        var classes = await catalog.ListClassesAsync(null, ct);
        var facultyByLower = faculties.ToDictionary(x => x.Name.ToLowerInvariant(), x => x, StringComparer.Ordinal);
        var classByFacultyAndLower = classes
            .GroupBy(x => x.FacultyId)
            .ToDictionary(
                g => g.Key,
                g => g.ToDictionary(c => c.Name.ToLowerInvariant(), c => c, StringComparer.Ordinal));

        var defaultDomain = ResolveDefaultDomain();
        var normalizedCodes = new List<string>(rawRows.Count);
        var normalizedUsernames = new List<string>(rawRows.Count);
        var codeCounts = new Dictionary<string, int>(StringComparer.Ordinal);
        var usernameCounts = new Dictionary<string, int>(StringComparer.Ordinal);

        foreach (var row in rawRows)
        {
            var code = row.StudentCode.Trim().ToUpperInvariant();
            if (code.Length > 0)
            {
                normalizedCodes.Add(code);
                codeCounts[code] = codeCounts.GetValueOrDefault(code) + 1;
            }

            var (candidateUsername, _) = ResolveCandidateUsername(code, row.SchoolEmail, defaultDomain);
            if (candidateUsername.Length is > 0 and <= 100)
            {
                normalizedUsernames.Add(candidateUsername);
                usernameCounts[candidateUsername] = usernameCounts.GetValueOrDefault(candidateUsername) + 1;
            }
        }

        var existingCodes = normalizedCodes.Count > 0
            ? await repository.FindExistingStudentCodesAsync(normalizedCodes.Distinct().ToArray(), ct)
            : [];
        var existingUsernames = normalizedUsernames.Count > 0
            ? await repository.FindExistingUsernamesAsync(normalizedUsernames.Distinct().ToArray(), ct)
            : [];

        var errors = new List<StudentImportRowErrorDto>();
        var previewRows = new List<StudentImportPreviewRowDto>(rawRows.Count);
        var validEntries = new List<ValidatedEntry>(rawRows.Count);
        var errorRowNumbers = new HashSet<int>();

        foreach (var row in rawRows)
        {
            var rowErrors = new List<StudentImportRowErrorDto>();
            void AddErr(string field, string reason) => rowErrors.Add(new(row.RowNumber, field, reason));

            var code = row.StudentCode.Trim().ToUpperInvariant();
            var codeValid = true;
            if (code.Length is 0 or > 40)
            {
                codeValid = false;
                AddErr("MaSinhVien", "Mã sinh viên bắt buộc, từ 1 đến 40 ký tự.");
            }
            else if (code.Any(char.IsControl) || code.Any(char.IsWhiteSpace))
            {
                codeValid = false;
                AddErr("MaSinhVien", "Mã sinh viên không được chứa khoảng trắng hoặc ký tự điều khiển.");
            }
            else
            {
                if (codeCounts.GetValueOrDefault(code) > 1)
                    AddErr("MaSinhVien", $"Mã sinh viên \"{code}\" bị trùng trong tệp Excel.");
                if (existingCodes.Contains(code))
                    AddErr("MaSinhVien", $"Mã sinh viên \"{code}\" đã tồn tại trong hệ thống.");
            }

            var fullName = row.FullName.Trim();
            if (fullName.Length is 0 or > 150)
                AddErr("HoTen", "Họ tên bắt buộc, từ 1 đến 150 ký tự.");
            else if (fullName.Any(char.IsControl))
                AddErr("HoTen", "Họ tên chứa ký tự không hợp lệ.");

            var rawFaculty = row.Faculty.Trim();
            var rawClass = row.ClassName.Trim();
            var canonicalFaculty = rawFaculty;
            var canonicalClass = rawClass;

            if (rawFaculty.Length is 0 or > 120)
            {
                AddErr("Khoa", "Khoa bắt buộc, từ 1 đến 120 ký tự.");
            }
            else if (!facultyByLower.TryGetValue(rawFaculty.ToLowerInvariant(), out var foundFaculty))
            {
                AddErr("Khoa", $"Khoa \"{rawFaculty}\" không có trong danh mục.");
            }
            else
            {
                canonicalFaculty = foundFaculty.Name;
                if (rawClass.Length is 0 or > 100)
                {
                    AddErr("Lop", "Lớp bắt buộc, từ 1 đến 100 ký tự.");
                }
                else if (!classByFacultyAndLower.TryGetValue(foundFaculty.Id, out var facClasses) ||
                         !facClasses.TryGetValue(rawClass.ToLowerInvariant(), out var foundClass))
                {
                    AddErr("Lop", $"Lớp \"{rawClass}\" không thuộc khoa \"{foundFaculty.Name}\" trong danh mục.");
                }
                else
                {
                    canonicalClass = foundClass.Name;
                }
            }

            if (rawFaculty.Length is 0 or > 120 && rawClass.Length is 0 or > 100)
            {
                AddErr("Lop", "Lớp bắt buộc, từ 1 đến 100 ký tự.");
            }

            var major = OptionalText(row.Major, 150, "NganhHoc", AddErr);
            var cohort = OptionalText(row.Cohort, 40, "KhoaHoc", AddErr);
            var gender = ParseGender(row.Gender, AddErr);
            var email = ValidateEmail(row.SchoolEmail, AddErr);
            var phone = ValidatePhone(row.Phone, AddErr);

            var hasRawEmail = !string.IsNullOrWhiteSpace(row.SchoolEmail);
            var usernameFromEmail = email is not null;
            var username = usernameFromEmail
                ? email!.ToLowerInvariant()
                : !hasRawEmail && codeValid
                    ? $"{code.ToLowerInvariant()}@{defaultDomain}"
                    : "";

            if (username.Length > 100)
            {
                AddErr(
                    usernameFromEmail ? "EmailTruong" : "MaSinhVien",
                    usernameFromEmail
                        ? "Email trường dùng làm tên đăng nhập tối đa 100 ký tự."
                        : "Tên đăng nhập sinh từ mã sinh viên vượt quá 100 ký tự.");
            }
            else if (username.Length > 0)
            {
                var usernameField = usernameFromEmail ? "EmailTruong" : "MaSinhVien";
                if (usernameCounts.GetValueOrDefault(username) > 1 &&
                    (usernameFromEmail || codeCounts.GetValueOrDefault(code) <= 1))
                {
                    AddErr(usernameField, $"Tên đăng nhập \"{username}\" bị trùng trong tệp Excel.");
                }
                if (existingUsernames.Contains(username))
                {
                    AddErr(usernameField, $"Tên đăng nhập \"{username}\" đã tồn tại trong hệ thống.");
                }
            }

            var isValid = rowErrors.Count == 0;
            if (!isValid)
            {
                errorRowNumbers.Add(row.RowNumber);
                errors.AddRange(rowErrors);
            }
            else
            {
                validEntries.Add(new ValidatedEntry(
                    row.RowNumber, code, username, fullName, canonicalFaculty, canonicalClass,
                    major, cohort, gender, email, phone));
            }

            previewRows.Add(new StudentImportPreviewRowDto(
                row.RowNumber, code, username, fullName, canonicalFaculty, canonicalClass,
                major, cohort, gender, email, phone, isValid));
        }

        var total = rawRows.Count;
        var errorCount = errorRowNumbers.Count;
        var validCount = total - errorCount;
        var preview = new StudentImportPreviewDto(
            total, validCount, errorCount, total > 0 && errorCount == 0, previewRows, errors);
        return (preview, validEntries);
    }

    private static string? OptionalText(string? raw, int maxLength, string field, Action<string, string> addError)
    {
        if (string.IsNullOrWhiteSpace(raw)) return null;
        var trimmed = raw.Trim();
        if (trimmed.Any(char.IsControl))
        {
            addError(field, "Nội dung chứa ký tự không hợp lệ.");
            return null;
        }
        if (trimmed.Length > maxLength)
        {
            addError(field, $"Tối đa {maxLength} ký tự.");
            return null;
        }
        return trimmed;
    }

    private static StudentGender? ParseGender(string? raw, Action<string, string> addError)
    {
        if (string.IsNullOrWhiteSpace(raw)) return null;
        var normalized = raw.Trim().ToLowerInvariant();
        return normalized switch
        {
            "nam" or "male" => StudentGender.Male,
            "nữ" or "nu" or "female" => StudentGender.Female,
            _ => Fail()
        };

        StudentGender? Fail()
        {
            addError("GioiTinh", "Giới tính chỉ nhận 'Nam', 'Nữ' hoặc để trống.");
            return null;
        }
    }

    private string ResolveDefaultDomain()
    {
        var raw = settings?.DefaultUsernameDomain?.Trim().TrimStart('@');
        return string.IsNullOrWhiteSpace(raw) ? "student.dthu.edu.vn" : raw.ToLowerInvariant();
    }

    private static (string Username, bool FromEmail) ResolveCandidateUsername(
        string normalizedCode, string? rawEmail, string defaultDomain)
    {
        if (!string.IsNullOrWhiteSpace(rawEmail))
        {
            var trimmed = rawEmail.Trim();
            if (trimmed.Length <= 254 && !trimmed.Any(char.IsControl) && IsValidEmailAddress(trimmed))
                return (trimmed.ToLowerInvariant(), true);
            return ("", true);
        }

        if (normalizedCode.Length is > 0 and <= 40 &&
            !normalizedCode.Any(char.IsControl) && !normalizedCode.Any(char.IsWhiteSpace))
        {
            return ($"{normalizedCode.ToLowerInvariant()}@{defaultDomain}", false);
        }

        return ("", false);
    }

    private static bool IsValidEmailAddress(string email) =>
        MailAddress.TryCreate(email, out var parsed) &&
        parsed.Address == email &&
        parsed.Host.Contains('.') &&
        !email.Any(char.IsWhiteSpace);

    private static string? ValidateEmail(string? raw, Action<string, string> addError)
    {
        var email = OptionalText(raw, 254, "EmailTruong", addError);
        if (email is null) return null;
        if (!IsValidEmailAddress(email))
        {
            addError("EmailTruong", "Địa chỉ email không hợp lệ.");
            return null;
        }
        return email;
    }

    private static string? ValidatePhone(string? raw, Action<string, string> addError)
    {
        var phone = OptionalText(raw, 24, "SoDienThoai", addError);
        if (phone is null) return null;
        if (phone.Count(char.IsAsciiDigit) is < 8 or > 15 ||
            phone.TrimStart('+').Any(c => !char.IsAsciiDigit(c) && c is not (' ' or '-' or '.')) ||
            phone.StartsWith("++", StringComparison.Ordinal))
        {
            addError("SoDienThoai", "Số điện thoại phải gồm 8 đến 15 chữ số.");
            return null;
        }
        return phone;
    }

    private static string GenerateInitialPassword()
    {
        // Exclude visually ambiguous characters (0/O, 1/l/I) for easier manual handoff.
        const string upper = "ABCDEFGHJKLMNPQRSTUVWXYZ";
        const string lower = "abcdefghijkmnopqrstuvwxyz";
        const string digits = "23456789";
        const string all = upper + lower + digits;

        var chars = new char[14];
        chars[0] = upper[RandomNumberGenerator.GetInt32(upper.Length)];
        chars[1] = lower[RandomNumberGenerator.GetInt32(lower.Length)];
        chars[2] = digits[RandomNumberGenerator.GetInt32(digits.Length)];
        for (var i = 3; i < chars.Length; i++)
            chars[i] = all[RandomNumberGenerator.GetInt32(all.Length)];

        for (var i = chars.Length - 1; i > 0; i--)
        {
            var j = RandomNumberGenerator.GetInt32(i + 1);
            (chars[i], chars[j]) = (chars[j], chars[i]);
        }
        return new string(chars);
    }
}
