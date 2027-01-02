using StudentLabor.Application.Features.Activities;
using StudentLabor.Domain;

namespace StudentLabor.Application.Features.Catalog;

public sealed record AcademicFacultyDto(
    Guid Id,
    string Name,
    bool IsActive,
    DateTimeOffset CreatedAt,
    int ClassCount = 0,
    int UsageCount = 0,
    bool CanDelete = false);

public sealed record AcademicClassDto(
    Guid Id,
    Guid FacultyId,
    string FacultyName,
    string Name,
    bool IsActive,
    DateTimeOffset CreatedAt,
    int UsageCount = 0,
    bool CanDelete = false,
    bool FacultyIsActive = true);

public sealed record CreateFacultyInput(string? Name);
public sealed record CreateClassInput(Guid? FacultyId, string? Name);
public sealed record SetCatalogStatusInput(bool IsActive);
public sealed record CatalogMismatchDto(string SourceType, string? Faculty, string? ClassName, int AffectedCount, string Reason);

public sealed record CatalogReferenceUsage(
    int ChildClasses,
    int Students,
    int Activities,
    int ClassRequests,
    int Announcements,
    int Signups)
{
    public int ReferenceTotal => Students + Activities + ClassRequests + Announcements + Signups;
    public bool IsUnused => ChildClasses == 0 && ReferenceTotal == 0;
}

public interface IAcademicCatalogRepository
{
    Task<IReadOnlyList<AcademicFacultyDto>> ListFacultiesAsync(bool activeOnly, CancellationToken ct);
    Task<IReadOnlyList<AcademicClassDto>> ListClassesAsync(Guid? facultyId, bool activeOnly, CancellationToken ct);
    Task<AcademicFaculty?> FindFacultyByIdAsync(Guid id, CancellationToken ct);
    Task<AcademicFaculty?> FindTrackedFacultyByIdAsync(Guid id, CancellationToken ct);
    Task<AcademicClass?> FindClassByIdAsync(Guid id, CancellationToken ct);
    Task<AcademicClass?> FindTrackedClassByIdAsync(Guid id, CancellationToken ct);
    Task<AcademicFaculty?> FindFacultyByNameAsync(string name, CancellationToken ct);
    Task<AcademicClass?> FindClassByNameAsync(Guid facultyId, string className, CancellationToken ct);
    Task<AcademicClass?> FindAnyActiveClassByNameAsync(string className, CancellationToken ct);
    Task<CatalogReferenceUsage> GetFacultyUsageAsync(AcademicFaculty faculty, CancellationToken ct);
    Task<CatalogReferenceUsage> GetClassUsageAsync(AcademicClass academicClass, string facultyName, CancellationToken ct);
    Task AddFacultyAsync(AcademicFaculty faculty, CancellationToken ct);
    Task AddClassAsync(AcademicClass academicClass, CancellationToken ct);
    Task SaveChangesAsync(CancellationToken ct);
    Task RemoveFacultyAsync(AcademicFaculty faculty, CancellationToken ct);
    Task RemoveClassAsync(AcademicClass academicClass, CancellationToken ct);
    Task<IReadOnlyList<CatalogMismatchDto>> ListMismatchesAsync(CancellationToken ct);
}

public sealed class AcademicCatalogService(
    IAcademicCatalogRepository repository,
    TimeProvider clock,
    ITransaction transaction)
{
    public Task<IReadOnlyList<AcademicFacultyDto>> ListFacultiesAsync(CancellationToken ct) =>
        ListFacultiesAsync(includeInactive: false, ct);

    public Task<IReadOnlyList<AcademicFacultyDto>> ListFacultiesAsync(bool includeInactive, CancellationToken ct) =>
        repository.ListFacultiesAsync(activeOnly: !includeInactive, ct);

    public Task<IReadOnlyList<AcademicClassDto>> ListClassesAsync(Guid? facultyId, CancellationToken ct) =>
        ListClassesAsync(facultyId, includeInactive: false, ct);

    public Task<IReadOnlyList<AcademicClassDto>> ListClassesAsync(Guid? facultyId, bool includeInactive, CancellationToken ct) =>
        repository.ListClassesAsync(facultyId, activeOnly: !includeInactive, ct);

    public Task<IReadOnlyList<CatalogMismatchDto>> GetMismatchesAsync(CancellationToken ct) =>
        repository.ListMismatchesAsync(ct);

    public async Task<AcademicFacultyDto> CreateFacultyAsync(CreateFacultyInput input, CancellationToken ct)
    {
        var validation = new InputValidation();
        var name = validation.Required(input.Name, 120, "name");
        if (name.Any(char.IsControl))
            validation.Add("name", "Tên khoa chứa ký tự không hợp lệ.");
        validation.Check();

        if (await repository.FindFacultyByNameAsync(name, ct) is { } existing)
        {
            var message = existing.IsActive
                ? "Khoa này đã tồn tại trong danh mục."
                : "Khoa này đã có trong danh mục nhưng đang ngừng sử dụng. Hãy bật \"Hiện mục đã ngừng sử dụng\" và chọn Kích hoạt lại.";
            throw new AppException("FACULTY_EXISTS", message, 409);
        }

        var faculty = new AcademicFaculty
        {
            Name = name,
            IsActive = true,
            CreatedAt = clock.GetUtcNow()
        };
        await repository.AddFacultyAsync(faculty, ct);
        return new AcademicFacultyDto(faculty.Id, faculty.Name, faculty.IsActive, faculty.CreatedAt,
            ClassCount: 0, UsageCount: 0, CanDelete: true);
    }

    public async Task<AcademicClassDto> CreateClassAsync(CreateClassInput input, CancellationToken ct)
    {
        var validation = new InputValidation();
        if (input.FacultyId is null || input.FacultyId == Guid.Empty)
            validation.Add("facultyId", "Vui lòng chọn khoa.");
        var name = validation.Required(input.Name, 100, "name");
        if (name.Any(char.IsControl))
            validation.Add("name", "Tên lớp chứa ký tự không hợp lệ.");
        validation.Check();

        var faculty = await repository.FindFacultyByIdAsync(input.FacultyId!.Value, ct)
            ?? throw AppException.Missing("FACULTY_NOT_FOUND", "Không tìm thấy khoa trong danh mục.");
        if (!faculty.IsActive)
            throw new AppException("FACULTY_INACTIVE", "Khoa đã ngừng hoạt động.", 409);

        if (await repository.FindClassByNameAsync(faculty.Id, name, ct) is { } existing)
        {
            var message = existing.IsActive
                ? "Lớp này đã tồn tại trong khoa đã chọn."
                : "Lớp này đã có trong khoa nhưng đang ngừng sử dụng. Hãy bật \"Hiện mục đã ngừng sử dụng\" và chọn Kích hoạt lại.";
            throw new AppException("CLASS_EXISTS", message, 409);
        }

        var academicClass = new AcademicClass
        {
            FacultyId = faculty.Id,
            Name = name,
            IsActive = true,
            CreatedAt = clock.GetUtcNow()
        };
        await repository.AddClassAsync(academicClass, ct);
        return new AcademicClassDto(academicClass.Id, faculty.Id, faculty.Name, academicClass.Name,
            academicClass.IsActive, academicClass.CreatedAt,
            UsageCount: 0, CanDelete: true, FacultyIsActive: faculty.IsActive);
    }

    public Task<AcademicFacultyDto> SetFacultyStatusAsync(Guid id, bool isActive, CancellationToken ct) =>
        transaction.RunAsync(async token =>
        {
            var faculty = await repository.FindTrackedFacultyByIdAsync(id, token)
                ?? throw AppException.Missing("FACULTY_NOT_FOUND", "Không tìm thấy khoa trong danh mục.");
            // Keep child classes' own IsActive flags intact; active class availability requires both faculty & class active.
            faculty.IsActive = isActive;
            await repository.SaveChangesAsync(token);
            var usage = await repository.GetFacultyUsageAsync(faculty, token);
            return new AcademicFacultyDto(faculty.Id, faculty.Name, faculty.IsActive, faculty.CreatedAt,
                usage.ChildClasses, usage.ReferenceTotal, usage.IsUnused);
        }, ct);

    public Task<AcademicClassDto> SetClassStatusAsync(Guid id, bool isActive, CancellationToken ct) =>
        transaction.RunAsync(async token =>
        {
            var academicClass = await repository.FindTrackedClassByIdAsync(id, token)
                ?? throw AppException.Missing("CLASS_NOT_FOUND", "Không tìm thấy lớp trong danh mục.");
            var faculty = await repository.FindFacultyByIdAsync(academicClass.FacultyId, token)
                ?? throw AppException.Missing("FACULTY_NOT_FOUND", "Không tìm thấy khoa trong danh mục.");
            if (isActive && !faculty.IsActive)
                throw new AppException("FACULTY_INACTIVE",
                    "Khoa chủ quản đang ngừng sử dụng. Hãy kích hoạt lại khoa trước khi kích hoạt lại lớp.", 409);

            academicClass.IsActive = isActive;
            await repository.SaveChangesAsync(token);
            var usage = await repository.GetClassUsageAsync(academicClass, faculty.Name, token);
            return new AcademicClassDto(academicClass.Id, faculty.Id, faculty.Name, academicClass.Name,
                academicClass.IsActive, academicClass.CreatedAt,
                usage.ReferenceTotal, usage.IsUnused, faculty.IsActive);
        }, ct);

    /// <summary>Returns the deleted faculty name so the audit filter can persist it in AuditLog.Reason.</summary>
    public Task<string> DeleteFacultyAsync(Guid id, CancellationToken ct) =>
        transaction.RunAsync(async token =>
        {
            var faculty = await repository.FindTrackedFacultyByIdAsync(id, token)
                ?? throw AppException.Missing("FACULTY_NOT_FOUND", "Không tìm thấy khoa trong danh mục.");
            var usage = await repository.GetFacultyUsageAsync(faculty, token);
            if (!usage.IsUnused)
                throw new AppException("FACULTY_IN_USE", BuildInUseMessage("Khoa", usage), 409);

            var deletedName = faculty.Name;
            await repository.RemoveFacultyAsync(faculty, token);
            return deletedName;
        }, ct);

    /// <summary>Returns "ClassName · FacultyName" so the audit filter can persist it in AuditLog.Reason.</summary>
    public Task<string> DeleteClassAsync(Guid id, CancellationToken ct) =>
        transaction.RunAsync(async token =>
        {
            var academicClass = await repository.FindTrackedClassByIdAsync(id, token)
                ?? throw AppException.Missing("CLASS_NOT_FOUND", "Không tìm thấy lớp trong danh mục.");
            var faculty = await repository.FindFacultyByIdAsync(academicClass.FacultyId, token)
                ?? throw AppException.Missing("FACULTY_NOT_FOUND", "Không tìm thấy khoa trong danh mục.");
            var usage = await repository.GetClassUsageAsync(academicClass, faculty.Name, token);
            if (!usage.IsUnused)
                throw new AppException("CLASS_IN_USE", BuildInUseMessage("Lớp", usage), 409);

            var deletedLabel = $"{academicClass.Name} · {faculty.Name}";
            await repository.RemoveClassAsync(academicClass, token);
            return deletedLabel;
        }, ct);

    public async Task<(string Faculty, string ClassName)> RequireValidStudentPairAsync(
        string facultyName, string className, CancellationToken ct)
    {
        var faculty = await repository.FindFacultyByNameAsync(facultyName.Trim(), ct);
        if (faculty is null || !faculty.IsActive)
            throw AppException.Invalid(new()
            {
                ["faculty"] = [faculty is null
                    ? "Khoa không có trong danh mục. Vui lòng chọn khoa từ danh mục."
                    : "Khoa đã ngừng sử dụng. Vui lòng chọn khoa đang hoạt động từ danh mục."]
            });

        var academicClass = await repository.FindClassByNameAsync(faculty.Id, className.Trim(), ct);
        if (academicClass is null || !academicClass.IsActive)
            throw AppException.Invalid(new()
            {
                ["className"] = [academicClass is null
                    ? $"Lớp không thuộc khoa \"{faculty.Name}\" trong danh mục."
                    : $"Lớp \"{academicClass.Name}\" đã ngừng sử dụng. Vui lòng chọn lớp đang hoạt động."]
            });

        return (faculty.Name, academicClass.Name);
    }

    public async Task<(string? EligibleFaculty, string? EligibleClassName, string? PriorityClassName)>
        ValidateActivityAudienceAsync(string? eligibleFaculty, string? eligibleClassName, string? priorityClassName,
            CancellationToken ct)
    {
        var facText = string.IsNullOrWhiteSpace(eligibleFaculty) ? null : eligibleFaculty.Trim();
        var clsText = string.IsNullOrWhiteSpace(eligibleClassName) ? null : eligibleClassName.Trim();
        var prioText = string.IsNullOrWhiteSpace(priorityClassName) ? null : priorityClassName.Trim();

        AcademicFaculty? resolvedFaculty = null;
        string? canonicalClass = null;
        string? canonicalPriority = null;

        if (facText is null && clsText is not null)
        {
            throw AppException.Invalid(new()
            {
                ["eligibleFaculty"] = ["Vui lòng chọn khoa trước khi chọn lớp được tham gia."]
            });
        }

        if (facText is not null)
        {
            resolvedFaculty = await repository.FindFacultyByNameAsync(facText, ct);
            if (resolvedFaculty is null || !resolvedFaculty.IsActive)
                throw AppException.Invalid(new()
                {
                    ["eligibleFaculty"] = [resolvedFaculty is null
                        ? "Khoa được tham gia không có trong danh mục."
                        : "Khoa được tham gia đã ngừng sử dụng."]
                });

            if (clsText is not null)
            {
                var foundClass = await repository.FindClassByNameAsync(resolvedFaculty.Id, clsText, ct);
                if (foundClass is null || !foundClass.IsActive)
                    throw AppException.Invalid(new()
                    {
                        ["eligibleClassName"] = [foundClass is null
                            ? $"Lớp không thuộc khoa \"{resolvedFaculty.Name}\" trong danh mục."
                            : $"Lớp \"{foundClass.Name}\" đã ngừng sử dụng."]
                    });
                canonicalClass = foundClass.Name;
            }
        }

        if (prioText is not null)
        {
            var foundPriority = resolvedFaculty is not null
                ? await repository.FindClassByNameAsync(resolvedFaculty.Id, prioText, ct)
                : await repository.FindAnyActiveClassByNameAsync(prioText, ct);
            if (foundPriority is null || !foundPriority.IsActive)
                throw AppException.Invalid(new()
                {
                    ["priorityClassName"] = ["Lớp ưu tiên không có trong danh mục đang hoạt động."]
                });
            canonicalPriority = foundPriority.Name;
        }

        return (resolvedFaculty?.Name, canonicalClass, canonicalPriority);
    }

    private static string BuildInUseMessage(string entityLabel, CatalogReferenceUsage usage)
    {
        var parts = new List<string>(6);
        if (usage.ChildClasses > 0) parts.Add($"{usage.ChildClasses} lớp trực thuộc");
        if (usage.Students > 0) parts.Add($"{usage.Students} sinh viên");
        if (usage.Activities > 0) parts.Add($"{usage.Activities} đợt lao động");
        if (usage.ClassRequests > 0) parts.Add($"{usage.ClassRequests} yêu cầu theo lớp");
        if (usage.Announcements > 0) parts.Add($"{usage.Announcements} thông báo đợt");
        if (usage.Signups > 0) parts.Add($"{usage.Signups} lượt đăng ký cũ");
        return $"{entityLabel} đang được sử dụng ({string.Join(", ", parts)}) nên không thể xóa. Hãy dùng chức năng Ngừng sử dụng để bảo toàn dữ liệu lịch sử.";
    }
}
