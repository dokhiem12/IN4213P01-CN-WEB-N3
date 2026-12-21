using Microsoft.EntityFrameworkCore;
using StudentLabor.Application;
using StudentLabor.Application.Features.Reports;
using StudentLabor.Domain;

namespace StudentLabor.Infrastructure.Persistence;

public sealed class LaborReportRepository(
    LaborDbContext db
) : ILaborReportRepository
{
    private sealed record ProgressRow(
        Guid Id,
        string StudentCode,
        string FullName,
        string Faculty,
        string ClassName,
        string? Cohort,
        decimal TotalSessions,
        int? RequiredSessions
    );

    public async Task<LaborReport> ReadAsync(
        LaborReportFilter filter,
        int? defaultRequiredSessions,
        DateTimeOffset fromInclusive,
        DateTimeOffset toExclusive,
        CancellationToken ct
    )
    {
        var students = db.Students.AsNoTracking();

        // Loc theo khoa, lop va khoa hoc.
        if (filter.Faculty is not null)
            students = students.Where(
                x => x.Faculty == filter.Faculty
            );

        if (filter.ClassName is not null)
            students = students.Where(
                x => x.ClassName == filter.ClassName
            );

        if (filter.Cohort is not null)
            students = students.Where(
                x => x.Cohort == filter.Cohort
            );

        // Tong so buoi lay tu so ghi nhan buoi.
        var rows = await (
            from student in students
            join reduction in db.Reductions.AsNoTracking()
                on student.Id equals reduction.StudentId
                into reductions
            from reduction in reductions.DefaultIfEmpty()
            select new ProgressRow(
                student.Id,
                student.StudentCode,
                student.FullName,
                student.Faculty,
                student.ClassName,
                student.Cohort,
                db.SessionCredits
                    .Where(x => x.StudentId == student.Id)
                    .Sum(x => (decimal?)x.Sessions) ?? 0m,
                defaultRequiredSessions == null
                    ? null
                    : reduction == null
                        ? defaultRequiredSessions
                        : (int?)reduction.RequiredSessions
            )
        ).ToListAsync(ct);

        var summary = Summarize(rows);

        // Thong ke theo khoa, lop va khoa hoc.
        var byFaculty = Group(rows, x => x.Faculty);
        var byClass = Group(rows, x => x.ClassName);
        var byCohort = Group(rows, x => x.Cohort);

        // Danh sach sinh vien con thieu buoi.
        var orderedShortfalls = rows
    .Where(x =>
        x.RequiredSessions.HasValue &&
        x.TotalSessions < x.RequiredSessions.Value)
    .OrderByDescending(x =>
        x.RequiredSessions!.Value - x.TotalSessions)
    .ThenBy(x => x.StudentCode)
    .ThenBy(x => x.Id);

IEnumerable<ProgressRow> selectedRows = filter.ExportAll
    ? orderedShortfalls
    : orderedShortfalls
        .Skip(Page<StudentShortfall>.Offset(filter.Page))
        .Take(Page<StudentShortfall>.Size + 1);

var shortfalls = selectedRows
    .Select(x => new StudentShortfall(
        x.Id,
        x.StudentCode,
        x.FullName,
        x.Faculty,
        x.ClassName,
        x.Cohort,
        x.TotalSessions,
        x.RequiredSessions!.Value,
        x.RequiredSessions.Value - x.TotalSessions
    ))
    .ToList();

var studentPage = filter.ExportAll
    ? new Page<StudentShortfall>(shortfalls, 1, false)
    : Page<StudentShortfall>.From(shortfalls, filter.Page);

        // Dang ky thuoc cac dot trong nam duoc chon.
        var registrations =
            from registration in db.Registrations.AsNoTracking()
            join student in students
                on registration.StudentId equals student.Id
            join activity in db.Activities.AsNoTracking()
                on registration.ActivityId equals activity.Id
            where activity.StartAt >= fromInclusive
                && activity.StartAt < toExclusive
            select new
            {
                registration.Id,
                registration.Status,
                activity.StartAt
            };

        // Thong ke trang thai dang ky.
        var statusCounts = await registrations
            .GroupBy(x => x.Status)
            .Select(g => new
            {
                Status = g.Key,
                Count = g.Count()
            })
            .ToDictionaryAsync(
                x => x.Status,
                x => x.Count,
                ct
            );

        var outcomes = new LaborOutcomeSummary(
            statusCounts.GetValueOrDefault(
                RegistrationStatus.Completed),
            statusCounts.GetValueOrDefault(
                RegistrationStatus.Absent),
            statusCounts.GetValueOrDefault(
                RegistrationStatus.Cancelled),
            statusCounts.GetValueOrDefault(
                RegistrationStatus.Registered)
        );

        // Chi tinh luot tham gia co diem danh co mat.
        var participating = await (
            from registration in registrations
            join attendance in db.Attendances.AsNoTracking()
                on registration.Id equals attendance.RegistrationId
            where attendance.Status == AttendanceStatus.Present
                && registration.Status != RegistrationStatus.Cancelled
                && registration.Status != RegistrationStatus.Absent
            group registration by registration.StartAt into g
            select new
            {
                StartAt = g.Key,
                Count = g.Count()
            }
        ).ToListAsync(ct);

        var monthCounts = participating
            .GroupBy(x => x.StartAt
                .ToOffset(VietnamTime.Offset).Month)
            .ToDictionary(
                g => g.Key,
                g => g.Sum(x => x.Count)
            );

        var monthly = Enumerable.Range(1, 12)
            .Select(month => new LaborMonthlyRow(
                month,
                monthCounts.GetValueOrDefault(month)
            ))
            .ToArray();

        // Du lieu cho cac bo loc.
        var faculties = await db.Students
            .AsNoTracking()
            .Select(x => x.Faculty)
            .Distinct()
            .OrderBy(x => x)
            .ToListAsync(ct);

        var classes = await db.Students
            .AsNoTracking()
            .Select(x => x.ClassName)
            .Distinct()
            .OrderBy(x => x)
            .ToListAsync(ct);

        var cohorts = await db.Students
            .AsNoTracking()
            .Where(x => x.Cohort != null && x.Cohort != "")
            .Select(x => x.Cohort!)
            .Distinct()
            .OrderBy(x => x)
            .ToListAsync(ct);

        return new LaborReport(
            filter.Year,
            summary,
            byFaculty,
            byClass,
            byCohort,
            monthly,
            outcomes,
            studentPage,
            new LaborReportOptions(
                faculties,
                classes,
                cohorts
            )
        );
    }

    private static LaborReportSummary Summarize(
        IEnumerable<ProgressRow> source
    )
    {
        var rows = source.ToArray();

        return new LaborReportSummary(
            rows.Length,
            rows.Count(x =>
                x.RequiredSessions is int required &&
                x.TotalSessions >= required),
            rows.Count(x =>
                x.RequiredSessions is int required &&
                x.TotalSessions < required),
            rows.Count(x =>
                !x.RequiredSessions.HasValue)
        );
    }

    private static IReadOnlyList<LaborReportGroup> Group(
        IEnumerable<ProgressRow> rows,
        Func<ProgressRow, string?> keySelector
    )
    {
        return rows
            .GroupBy(keySelector)
            .OrderBy(g => g.Key)
            .Select(g => new LaborReportGroup(
                g.Key,
                Summarize(g)
            ))
            .ToArray();
    }
}