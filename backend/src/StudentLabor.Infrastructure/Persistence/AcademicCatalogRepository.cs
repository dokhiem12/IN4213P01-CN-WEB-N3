using Microsoft.EntityFrameworkCore;
using Npgsql;
using StudentLabor.Application;
using StudentLabor.Application.Features.Catalog;
using StudentLabor.Domain;

namespace StudentLabor.Infrastructure.Persistence;

public sealed class AcademicCatalogRepository(LaborDbContext db) : IAcademicCatalogRepository
{
    public async Task<IReadOnlyList<AcademicFacultyDto>> ListFacultiesAsync(bool activeOnly, CancellationToken ct)
    {
        var query = db.Faculties.AsNoTracking();
        if (activeOnly) query = query.Where(x => x.IsActive);
        return await query.OrderBy(x => x.Name)
            .Select(x => new AcademicFacultyDto(x.Id, x.Name, x.IsActive, x.CreatedAt))
            .ToListAsync(ct);
    }

    public async Task<IReadOnlyList<AcademicClassDto>> ListClassesAsync(Guid? facultyId, bool activeOnly, CancellationToken ct)
    {
        var query = from c in db.AcademicClasses.AsNoTracking()
                    join f in db.Faculties.AsNoTracking() on c.FacultyId equals f.Id
                    where (!activeOnly || (c.IsActive && f.IsActive)) &&
                          (!facultyId.HasValue || c.FacultyId == facultyId.Value)
                    orderby f.Name, c.Name
                    select new AcademicClassDto(c.Id, c.FacultyId, f.Name, c.Name, c.IsActive, c.CreatedAt);
        return await query.ToListAsync(ct);
    }

    public Task<AcademicFaculty?> FindFacultyByIdAsync(Guid id, CancellationToken ct) =>
        db.Faculties.AsNoTracking().SingleOrDefaultAsync(x => x.Id == id, ct);

    public Task<AcademicFaculty?> FindFacultyByNameAsync(string name, CancellationToken ct)
    {
        var lowered = name.Trim().ToLowerInvariant();
        return db.Faculties.AsNoTracking().SingleOrDefaultAsync(x => x.Name.ToLower() == lowered, ct);
    }

    public Task<AcademicClass?> FindClassByNameAsync(Guid facultyId, string className, CancellationToken ct)
    {
        var lowered = className.Trim().ToLowerInvariant();
        return db.AcademicClasses.AsNoTracking()
            .SingleOrDefaultAsync(x => x.FacultyId == facultyId && x.Name.ToLower() == lowered, ct);
    }

    public Task<AcademicClass?> FindAnyActiveClassByNameAsync(string className, CancellationToken ct)
    {
        var lowered = className.Trim().ToLowerInvariant();
        return (from c in db.AcademicClasses.AsNoTracking()
                join f in db.Faculties.AsNoTracking() on c.FacultyId equals f.Id
                where c.IsActive && f.IsActive && c.Name.ToLower() == lowered
                select c).FirstOrDefaultAsync(ct);
    }

    public async Task AddFacultyAsync(AcademicFaculty faculty, CancellationToken ct)
    {
        db.Faculties.Add(faculty);
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException error) when (error.InnerException is PostgresException
        { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            throw new AppException("FACULTY_EXISTS", "Khoa này đã tồn tại trong danh mục.", 409);
        }
    }

    public async Task AddClassAsync(AcademicClass academicClass, CancellationToken ct)
    {
        db.AcademicClasses.Add(academicClass);
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException error) when (error.InnerException is PostgresException
        { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            throw new AppException("CLASS_EXISTS", "Lớp này đã tồn tại trong khoa đã chọn.", 409);
        }
    }

    /// <summary>
    /// Exact-string reconciliation against active catalog entries. Never auto-merges or modifies legacy rows.
    /// </summary>
    public async Task<IReadOnlyList<CatalogMismatchDto>> ListMismatchesAsync(CancellationToken ct)
    {
        var activeFaculties = await db.Faculties.AsNoTracking()
            .Where(x => x.IsActive)
            .ToDictionaryAsync(x => x.Id, x => x.Name, ct);
        var facultyNames = new HashSet<string>(activeFaculties.Values, StringComparer.Ordinal);

        var activeClasses = await db.AcademicClasses.AsNoTracking()
            .Where(x => x.IsActive)
            .Select(x => new { x.FacultyId, x.Name })
            .ToListAsync(ct);
        var validPairs = new HashSet<(string Faculty, string ClassName)>();
        var validClassNames = new HashSet<string>(StringComparer.Ordinal);
        foreach (var item in activeClasses)
        {
            if (activeFaculties.TryGetValue(item.FacultyId, out var facultyName))
            {
                validPairs.Add((facultyName, item.Name));
                validClassNames.Add(item.Name);
            }
        }

        var mismatches = new List<CatalogMismatchDto>();

        var studentGroups = await db.Students.AsNoTracking()
            .GroupBy(x => new { x.Faculty, x.ClassName })
            .Select(g => new { g.Key.Faculty, g.Key.ClassName, Count = g.Count() })
            .ToListAsync(ct);
        foreach (var g in studentGroups.OrderBy(x => x.Faculty, StringComparer.Ordinal).ThenBy(x => x.ClassName, StringComparer.Ordinal))
        {
            if (!facultyNames.Contains(g.Faculty))
            {
                mismatches.Add(new("Student", g.Faculty, g.ClassName, g.Count, "Khoa chưa có trong danh mục."));
            }
            else if (!validPairs.Contains((g.Faculty, g.ClassName)))
            {
                mismatches.Add(new("Student", g.Faculty, g.ClassName, g.Count, "Lớp chưa khớp với khoa trong danh mục."));
            }
        }

        var eligibleGroups = await db.Activities.AsNoTracking()
            .Where(x => x.EligibleFaculty != null || x.EligibleClassName != null)
            .GroupBy(x => new { x.EligibleFaculty, x.EligibleClassName })
            .Select(g => new { g.Key.EligibleFaculty, g.Key.EligibleClassName, Count = g.Count() })
            .ToListAsync(ct);
        foreach (var g in eligibleGroups.OrderBy(x => x.EligibleFaculty, StringComparer.Ordinal).ThenBy(x => x.EligibleClassName, StringComparer.Ordinal))
        {
            if (g.EligibleFaculty is null && g.EligibleClassName is not null)
            {
                mismatches.Add(new("ActivityEligible", null, g.EligibleClassName, g.Count, "Đợt chỉ định lớp nhưng chưa chọn khoa."));
            }
            else if (g.EligibleFaculty is not null && !facultyNames.Contains(g.EligibleFaculty))
            {
                mismatches.Add(new("ActivityEligible", g.EligibleFaculty, g.EligibleClassName, g.Count, "Khoa đối tượng chưa có trong danh mục."));
            }
            else if (g.EligibleFaculty is not null && g.EligibleClassName is not null &&
                     !validPairs.Contains((g.EligibleFaculty, g.EligibleClassName)))
            {
                mismatches.Add(new("ActivityEligible", g.EligibleFaculty, g.EligibleClassName, g.Count, "Lớp đối tượng không thuộc khoa trong danh mục."));
            }
        }

        var priorityGroups = await db.Activities.AsNoTracking()
            .Where(x => x.PriorityClassName != null)
            .GroupBy(x => x.PriorityClassName!)
            .Select(g => new { ClassName = g.Key, Count = g.Count() })
            .ToListAsync(ct);
        foreach (var g in priorityGroups.OrderBy(x => x.ClassName, StringComparer.Ordinal))
        {
            if (!validClassNames.Contains(g.ClassName))
            {
                mismatches.Add(new("ActivityPriority", null, g.ClassName, g.Count, "Lớp ưu tiên chưa có trong danh mục."));
            }
        }

        return mismatches;
    }
}
