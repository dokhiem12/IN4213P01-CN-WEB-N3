using StudentLabor.Domain;

namespace StudentLabor.Application.Features.Catalog;

public sealed record AcademicFacultyDto(Guid Id, string Name, bool IsActive, DateTimeOffset CreatedAt);
public sealed record AcademicClassDto(Guid Id, Guid FacultyId, string FacultyName, string Name, bool IsActive, DateTimeOffset CreatedAt);
public sealed record CreateFacultyInput(string? Name);
public sealed record CreateClassInput(Guid? FacultyId, string? Name);
public sealed record CatalogMismatchDto(string SourceType, string? Faculty, string? ClassName, int AffectedCount, string Reason);

public interface IAcademicCatalogRepository
{
    Task<IReadOnlyList<AcademicFacultyDto>> ListFacultiesAsync(bool activeOnly, CancellationToken ct);
    Task<IReadOnlyList<AcademicClassDto>> ListClassesAsync(Guid? facultyId, bool activeOnly, CancellationToken ct);
    Task<AcademicFaculty?> FindFacultyByIdAsync(Guid id, CancellationToken ct);
    Task<AcademicFaculty?> FindFacultyByNameAsync(string name, CancellationToken ct);
    Task<AcademicClass?> FindClassByNameAsync(Guid facultyId, string className, CancellationToken ct);
    Task<AcademicClass?> FindAnyActiveClassByNameAsync(string className, CancellationToken ct);
    Task AddFacultyAsync(AcademicFaculty faculty, CancellationToken ct);
    Task AddClassAsync(AcademicClass academicClass, CancellationToken ct);
    Task<IReadOnlyList<CatalogMismatchDto>> ListMismatchesAsync(CancellationToken ct);
}

public sealed class AcademicCatalogService(IAcademicCatalogRepository repository, TimeProvider clock)
{
    public Task<IReadOnlyList<AcademicFacultyDto>> ListFacultiesAsync(CancellationToken ct) =>
        repository.ListFacultiesAsync(activeOnly: true, ct);

    public Task<IReadOnlyList<AcademicClassDto>> ListClassesAsync(Guid? facultyId, CancellationToken ct) =>
        repository.ListClassesAsync(facultyId, activeOnly: true, ct);

    public Task<IReadOnlyList<CatalogMismatchDto>> GetMismatchesAsync(CancellationToken ct) =>
        repository.ListMismatchesAsync(ct);

    public async Task<AcademicFacultyDto> CreateFacultyAsync(CreateFacultyInput input, CancellationToken ct)
    {
        var validation = new InputValidation();
        var name = validation.Required(input.Name, 120, "name");
        if (name.Any(char.IsControl))
            validation.Add("name", "Tên khoa chứa ký tự không hợp lệ.");
        validation.Check();

        if (await repository.FindFacultyByNameAsync(name, ct) is not null)
            throw new AppException("FACULTY_EXISTS", "Khoa này đã tồn tại trong danh mục.", 409);

        var faculty = new AcademicFaculty
        {
            Name = name,
            IsActive = true,
            CreatedAt = clock.GetUtcNow()
        };
        await repository.AddFacultyAsync(faculty, ct);
        return new AcademicFacultyDto(faculty.Id, faculty.Name, faculty.IsActive, faculty.CreatedAt);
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

        if (await repository.FindClassByNameAsync(faculty.Id, name, ct) is not null)
            throw new AppException("CLASS_EXISTS", "Lớp này đã tồn tại trong khoa đã chọn.", 409);

        var academicClass = new AcademicClass
        {
            FacultyId = faculty.Id,
            Name = name,
            IsActive = true,
            CreatedAt = clock.GetUtcNow()
        };
        await repository.AddClassAsync(academicClass, ct);
        return new AcademicClassDto(academicClass.Id, faculty.Id, faculty.Name, academicClass.Name, academicClass.IsActive, academicClass.CreatedAt);
    }

    public async Task<(string Faculty, string ClassName)> RequireValidStudentPairAsync(
        string facultyName, string className, CancellationToken ct)
    {
        var faculty = await repository.FindFacultyByNameAsync(facultyName.Trim(), ct);
        if (faculty is null || !faculty.IsActive)
            throw AppException.Invalid(new()
            {
                ["faculty"] = ["Khoa không có trong danh mục. Vui lòng chọn khoa từ danh mục."]
            });

        var academicClass = await repository.FindClassByNameAsync(faculty.Id, className.Trim(), ct);
        if (academicClass is null || !academicClass.IsActive)
            throw AppException.Invalid(new()
            {
                ["className"] = [$"Lớp không thuộc khoa \"{faculty.Name}\" trong danh mục."]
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
                    ["eligibleFaculty"] = ["Khoa được tham gia không có trong danh mục."]
                });

            if (clsText is not null)
            {
                var foundClass = await repository.FindClassByNameAsync(resolvedFaculty.Id, clsText, ct);
                if (foundClass is null || !foundClass.IsActive)
                    throw AppException.Invalid(new()
                    {
                        ["eligibleClassName"] = [$"Lớp không thuộc khoa \"{resolvedFaculty.Name}\" trong danh mục."]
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
                    ["priorityClassName"] = ["Lớp ưu tiên không có trong danh mục."]
                });
            canonicalPriority = foundPriority.Name;
        }

        return (resolvedFaculty?.Name, canonicalClass, canonicalPriority);
    }
}
