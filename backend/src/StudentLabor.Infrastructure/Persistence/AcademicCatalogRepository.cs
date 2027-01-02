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
        var faculties = await query.OrderBy(x => x.Name).ToListAsync(ct);
        if (faculties.Count == 0) return [];

        var classCounts = await db.AcademicClasses.AsNoTracking()
            .GroupBy(x => x.FacultyId)
            .Select(g => new { g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.Key, x => x.Count, ct);

        var studentCounts = await db.Students.AsNoTracking()
            .GroupBy(x => x.Faculty.ToLower())
            .Select(g => new { Key = g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.Key, x => x.Count, StringComparer.Ordinal, ct);

        var activityCounts = await db.Activities.AsNoTracking()
            .Where(x => x.EligibleFaculty != null)
            .GroupBy(x => x.EligibleFaculty!.ToLower())
            .Select(g => new { Key = g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.Key, x => x.Count, StringComparer.Ordinal, ct);

        var requestCounts = await db.ClassRequests.AsNoTracking()
            .GroupBy(x => x.Faculty.ToLower())
            .Select(g => new { Key = g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.Key, x => x.Count, StringComparer.Ordinal, ct);

        var announcementCounts = await db.Announcements.AsNoTracking()
            .Where(x => x.Faculty != null)
            .GroupBy(x => x.Faculty!.ToLower())
            .Select(g => new { Key = g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.Key, x => x.Count, StringComparer.Ordinal, ct);

        var signupCounts = await db.Signups.AsNoTracking()
            .GroupBy(x => x.Faculty.ToLower())
            .Select(g => new { Key = g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.Key, x => x.Count, StringComparer.Ordinal, ct);

        return faculties.Select(f =>
        {
            var lower = f.Name.ToLowerInvariant();
            var classes = classCounts.GetValueOrDefault(f.Id);
            var usage = studentCounts.GetValueOrDefault(lower)
                + activityCounts.GetValueOrDefault(lower)
                + requestCounts.GetValueOrDefault(lower)
                + announcementCounts.GetValueOrDefault(lower)
                + signupCounts.GetValueOrDefault(lower);
            return new AcademicFacultyDto(f.Id, f.Name, f.IsActive, f.CreatedAt,
                ClassCount: classes, UsageCount: usage, CanDelete: classes == 0 && usage == 0);
        }).ToArray();
    }

    public async Task<IReadOnlyList<AcademicClassDto>> ListClassesAsync(Guid? facultyId, bool activeOnly, CancellationToken ct)
    {
        var items = await (from c in db.AcademicClasses.AsNoTracking()
                           join f in db.Faculties.AsNoTracking() on c.FacultyId equals f.Id
                           where (!activeOnly || (c.IsActive && f.IsActive)) &&
                                 (!facultyId.HasValue || c.FacultyId == facultyId.Value)
                           orderby f.Name, c.Name
                           select new
                           {
                               c.Id,
                               c.FacultyId,
                               FacultyName = f.Name,
                               FacultyIsActive = f.IsActive,
                               c.Name,
                               c.IsActive,
                               c.CreatedAt
                           }).ToListAsync(ct);
        if (items.Count == 0) return [];

        var studentCounts = await db.Students.AsNoTracking()
            .GroupBy(x => new { Faculty = x.Faculty.ToLower(), ClassName = x.ClassName.ToLower() })
            .Select(g => new { g.Key.Faculty, g.Key.ClassName, Count = g.Count() })
            .ToListAsync(ct);
        var studentMap = studentCounts.ToDictionary(
            x => (x.Faculty, x.ClassName), x => x.Count);

        var activityGroups = await db.Activities.AsNoTracking()
            .Where(x => x.EligibleClassName != null || x.PriorityClassName != null)
            .GroupBy(x => new
            {
                EligibleFaculty = x.EligibleFaculty != null ? x.EligibleFaculty.ToLower() : null,
                EligibleClassName = x.EligibleClassName != null ? x.EligibleClassName.ToLower() : null,
                PriorityClassName = x.PriorityClassName != null ? x.PriorityClassName.ToLower() : null
            })
            .Select(g => new { g.Key.EligibleFaculty, g.Key.EligibleClassName, g.Key.PriorityClassName, Count = g.Count() })
            .ToListAsync(ct);

        var requestCounts = await db.ClassRequests.AsNoTracking()
            .GroupBy(x => new { Faculty = x.Faculty.ToLower(), ClassName = x.ClassName.ToLower() })
            .Select(g => new { g.Key.Faculty, g.Key.ClassName, Count = g.Count() })
            .ToListAsync(ct);
        var requestMap = requestCounts.ToDictionary(
            x => (x.Faculty, x.ClassName), x => x.Count);

        var announcementGroups = await db.Announcements.AsNoTracking()
            .Where(x => x.ClassName != null)
            .GroupBy(x => new
            {
                Faculty = x.Faculty != null ? x.Faculty.ToLower() : null,
                ClassName = x.ClassName!.ToLower()
            })
            .Select(g => new { g.Key.Faculty, g.Key.ClassName, Count = g.Count() })
            .ToListAsync(ct);

        var signupCounts = await db.Signups.AsNoTracking()
            .GroupBy(x => new { Faculty = x.Faculty.ToLower(), ClassName = x.ClassName.ToLower() })
            .Select(g => new { g.Key.Faculty, g.Key.ClassName, Count = g.Count() })
            .ToListAsync(ct);
        var signupMap = signupCounts.ToDictionary(
            x => (x.Faculty, x.ClassName), x => x.Count);

        return items.Select(item =>
        {
            var facLower = item.FacultyName.ToLowerInvariant();
            var clsLower = item.Name.ToLowerInvariant();

            var activities = 0;
            foreach (var g in activityGroups)
            {
                var matchesEligible = g.EligibleClassName == clsLower &&
                    (g.EligibleFaculty is null || g.EligibleFaculty == facLower);
                var matchesPriority = g.PriorityClassName == clsLower;
                if (matchesEligible || matchesPriority) activities += g.Count;
            }

            var announcements = 0;
            foreach (var g in announcementGroups)
            {
                if (g.ClassName == clsLower && (g.Faculty is null || g.Faculty == facLower))
                    announcements += g.Count;
            }

            var usage = studentMap.GetValueOrDefault((facLower, clsLower))
                + activities
                + requestMap.GetValueOrDefault((facLower, clsLower))
                + announcements
                + signupMap.GetValueOrDefault((facLower, clsLower));

            return new AcademicClassDto(item.Id, item.FacultyId, item.FacultyName, item.Name,
                item.IsActive, item.CreatedAt,
                UsageCount: usage, CanDelete: usage == 0, FacultyIsActive: item.FacultyIsActive);
        }).ToArray();
    }

    public Task<AcademicFaculty?> FindFacultyByIdAsync(Guid id, CancellationToken ct) =>
        db.Faculties.AsNoTracking().SingleOrDefaultAsync(x => x.Id == id, ct);

    public Task<AcademicFaculty?> FindTrackedFacultyByIdAsync(Guid id, CancellationToken ct) =>
        db.Faculties.SingleOrDefaultAsync(x => x.Id == id, ct);

    public Task<AcademicClass?> FindClassByIdAsync(Guid id, CancellationToken ct) =>
        db.AcademicClasses.AsNoTracking().SingleOrDefaultAsync(x => x.Id == id, ct);

    public Task<AcademicClass?> FindTrackedClassByIdAsync(Guid id, CancellationToken ct) =>
        db.AcademicClasses.SingleOrDefaultAsync(x => x.Id == id, ct);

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

    public async Task<CatalogReferenceUsage> GetFacultyUsageAsync(AcademicFaculty faculty, CancellationToken ct)
    {
        var facLower = faculty.Name.ToLowerInvariant();
        var childClasses = await db.AcademicClasses.AsNoTracking().CountAsync(x => x.FacultyId == faculty.Id, ct);
        var students = await db.Students.AsNoTracking().CountAsync(x => x.Faculty.ToLower() == facLower, ct);
        var activities = await db.Activities.AsNoTracking()
            .CountAsync(x => x.EligibleFaculty != null && x.EligibleFaculty.ToLower() == facLower, ct);
        var requests = await db.ClassRequests.AsNoTracking().CountAsync(x => x.Faculty.ToLower() == facLower, ct);
        var announcements = await db.Announcements.AsNoTracking()
            .CountAsync(x => x.Faculty != null && x.Faculty.ToLower() == facLower, ct);
        var signups = await db.Signups.AsNoTracking().CountAsync(x => x.Faculty.ToLower() == facLower, ct);
        return new CatalogReferenceUsage(childClasses, students, activities, requests, announcements, signups);
    }

    public async Task<CatalogReferenceUsage> GetClassUsageAsync(AcademicClass academicClass, string facultyName, CancellationToken ct)
    {
        var facLower = facultyName.ToLowerInvariant();
        var clsLower = academicClass.Name.ToLowerInvariant();
        var students = await db.Students.AsNoTracking()
            .CountAsync(x => x.Faculty.ToLower() == facLower && x.ClassName.ToLower() == clsLower, ct);
        var activities = await db.Activities.AsNoTracking()
            .CountAsync(x =>
                (x.EligibleClassName != null && x.EligibleClassName.ToLower() == clsLower &&
                 (x.EligibleFaculty == null || x.EligibleFaculty.ToLower() == facLower)) ||
                (x.PriorityClassName != null && x.PriorityClassName.ToLower() == clsLower), ct);
        var requests = await db.ClassRequests.AsNoTracking()
            .CountAsync(x => x.Faculty.ToLower() == facLower && x.ClassName.ToLower() == clsLower, ct);
        var announcements = await db.Announcements.AsNoTracking()
            .CountAsync(x => x.ClassName != null && x.ClassName.ToLower() == clsLower &&
                             (x.Faculty == null || x.Faculty.ToLower() == facLower), ct);
        var signups = await db.Signups.AsNoTracking()
            .CountAsync(x => x.Faculty.ToLower() == facLower && x.ClassName.ToLower() == clsLower, ct);
        return new CatalogReferenceUsage(0, students, activities, requests, announcements, signups);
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

    public Task SaveChangesAsync(CancellationToken ct) => db.SaveChangesAsync(ct);

    public async Task RemoveFacultyAsync(AcademicFaculty faculty, CancellationToken ct)
    {
        db.Faculties.Remove(faculty);
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException error) when (error.InnerException is PostgresException
        { SqlState: PostgresErrorCodes.ForeignKeyViolation })
        {
            throw new AppException("FACULTY_IN_USE",
                "Khoa vẫn còn lớp trực thuộc hoặc dữ liệu tham chiếu nên không thể xóa. Hãy dùng chức năng Ngừng sử dụng.", 409);
        }
    }

    public Task RemoveClassAsync(AcademicClass academicClass, CancellationToken ct)
    {
        db.AcademicClasses.Remove(academicClass);
        return db.SaveChangesAsync(ct);
    }

    /// <summary>
    /// Exact-string reconciliation against ALL catalog entries (both active and deactivated/archived).
    /// Never auto-merges or modifies legacy rows.
    /// </summary>
    public async Task<IReadOnlyList<CatalogMismatchDto>> ListMismatchesAsync(CancellationToken ct)
    {
        var allFaculties = await db.Faculties.AsNoTracking()
            .ToDictionaryAsync(x => x.Id, x => x.Name, ct);
        var facultyNames = new HashSet<string>(allFaculties.Values, StringComparer.Ordinal);

        var allClasses = await db.AcademicClasses.AsNoTracking()
            .Select(x => new { x.FacultyId, x.Name })
            .ToListAsync(ct);
        var validPairs = new HashSet<(string Faculty, string ClassName)>();
        var validClassNames = new HashSet<string>(StringComparer.Ordinal);
        foreach (var item in allClasses)
        {
            if (allFaculties.TryGetValue(item.FacultyId, out var facultyName))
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
