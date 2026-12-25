using Microsoft.EntityFrameworkCore;
using StudentLabor.Application;
using StudentLabor.Application.Features.Reports;
using StudentLabor.Domain;

namespace StudentLabor.Infrastructure.Persistence;

public sealed class LaborReportRepository(
    LaborDbContext db
) : ILaborReportRepository
{
    private sealed class ProgressRow
    {
        public Guid Id { get; init; }
        public string StudentCode { get; init; } = "";
        public string FullName { get; init; } = "";
        public string Faculty { get; init; } = "";
        public string ClassName { get; init; } = "";
        public string? Cohort { get; init; }
        public decimal TotalSessions { get; init; }
        public int? RequiredSessions { get; init; }
    }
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

        // Tinh tong so buoi truc tiep tren database.
var credits =
    from credit in db.SessionCredits.AsNoTracking()
    join student in students
        on credit.StudentId equals student.Id
    group credit by credit.StudentId into g
    select new
    {
        StudentId = g.Key,
        TotalSessions = g.Sum(x => x.Sessions)
    };

// Giu truy van o dang IQueryable, chua tai du lieu len RAM.
var rows =
    from student in students
    join reduction in db.Reductions.AsNoTracking()
        on student.Id equals reduction.StudentId
        into reductions
    from reduction in reductions.DefaultIfEmpty()
    join credit in credits
        on student.Id equals credit.StudentId
        into studentCredits
    from credit in studentCredits.DefaultIfEmpty()
    select new ProgressRow
    {
        Id = student.Id,
        StudentCode = student.StudentCode,
        FullName = student.FullName,
        Faculty = student.Faculty,
        ClassName = student.ClassName,
        Cohort = student.Cohort,
        TotalSessions = (decimal?)credit.TotalSessions ?? 0m,
        RequiredSessions = defaultRequiredSessions == null
            ? null
            : reduction == null
                ? defaultRequiredSessions
                : (int?)reduction.RequiredSessions
    };

// Thong ke tung don vi truc tiep tren database.
var byFaculty = await GroupAsync(
    rows.GroupBy(x => x.Faculty), ct);

var byClass = await GroupAsync(
    rows.GroupBy(x => x.ClassName), ct);

var byCohort = await GroupAsync(
    rows.GroupBy(x => x.Cohort), ct);

// Tong hop tu ket qua da thong ke theo khoa.
var summary = new LaborReportSummary(
    byFaculty.Sum(x => x.Summary.TotalStudents),
    byFaculty.Sum(x => x.Summary.CompletedStudents),
    byFaculty.Sum(x => x.Summary.IncompleteStudents),
    byFaculty.Sum(x => x.Summary.NoPolicyStudents)
);

// Loc va sap xep sinh vien thieu buoi tren database.
IQueryable<ProgressRow> selectedRows = rows
    .Where(x =>
        x.RequiredSessions.HasValue &&
        x.TotalSessions < x.RequiredSessions.Value)
    .OrderByDescending(x =>
        x.RequiredSessions!.Value - x.TotalSessions)
    .ThenBy(x => x.StudentCode)
    .ThenBy(x => x.Id);

// Chi phan trang khi xem bao cao.
// Xuat Excel/PDF se lay day du du lieu theo bo loc.
if (!filter.ExportAll)
{
    selectedRows = selectedRows
        .Skip(Page<StudentShortfall>.Offset(filter.Page))
        .Take(Page<StudentShortfall>.Size + 1);
}

// Chi tai du lieu sau khi da loc, sap xep va phan trang.
var shortfalls = await selectedRows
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
    .ToListAsync(ct);

var studentPage = filter.ExportAll
    ? new Page<StudentShortfall>(shortfalls, 1, false)
    : Page<StudentShortfall>.From(shortfalls, filter.Page);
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

    private static async Task<IReadOnlyList<LaborReportGroup>> GroupAsync(
    IQueryable<IGrouping<string?, ProgressRow>> groups,
    CancellationToken ct)
{
    var results = await groups
        .Select(g => new
        {
            Name = g.Key,
            Total = g.Count(),
            Completed = g.Count(x =>
                x.RequiredSessions.HasValue &&
                x.TotalSessions >= x.RequiredSessions.Value),
            Incomplete = g.Count(x =>
                x.RequiredSessions.HasValue &&
                x.TotalSessions < x.RequiredSessions.Value),
            NoPolicy = g.Count(x =>
                !x.RequiredSessions.HasValue)
        })
        .OrderBy(x => x.Name != null)
        .ThenBy(x => x.Name)
        .ToListAsync(ct);

    return results
        .Select(x => new LaborReportGroup(
            x.Name,
            new LaborReportSummary(
                x.Total,
                x.Completed,
                x.Incomplete,
                x.NoPolicy
            )
        ))
        .ToArray();
}
}