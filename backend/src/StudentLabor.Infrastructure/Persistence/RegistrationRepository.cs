using Microsoft.EntityFrameworkCore;
using StudentLabor.Application;
using StudentLabor.Application.Features.Activities;
using StudentLabor.Application.Features.Identity;
using StudentLabor.Application.Features.Registrations;
using StudentLabor.Domain;

namespace StudentLabor.Infrastructure.Persistence;

public sealed class RegistrationRepository(LaborDbContext db) : IRegistrationRepository, ILaborResultsReader
{
    public async Task<bool> LockStudentAsync(Guid studentId, CancellationToken ct) =>
        (await db.Students.FromSqlInterpolated($"""SELECT * FROM students WHERE "Id" = {studentId} FOR UPDATE""")
            .AsNoTracking().ToListAsync(ct)).Count > 0;

    public Task<bool> AlreadyRegisteredAsync(Guid activityId, Guid studentId, CancellationToken ct) =>
        db.Registrations.AnyAsync(x => x.ActivityId == activityId && x.StudentId == studentId, ct);

    public Task<bool> ScheduleConflictAsync(Guid studentId, DateTimeOffset start, DateTimeOffset end,
        DateTimeOffset now, CancellationToken ct) =>
        (from registration in db.Registrations
         join activity in db.Activities on registration.ActivityId equals activity.Id
         where registration.StudentId == studentId && registration.Status == RegistrationStatus.Registered &&
             activity.EndAt > now && activity.StartAt < end && start < activity.EndAt
         select registration.Id).AnyAsync(ct);

    public Task AddRegistrationAsync(LaborRegistration registration, CancellationToken ct)
    {
        db.Registrations.Add(registration);
        return Task.CompletedTask;
    }

    public async Task<Page<HistoryItem>> HistoryAsync(Guid studentId, RegistrationStatus? status, int page,
        DateTimeOffset? from, DateTimeOffset? to, CancellationToken ct)
    {
        var query = History(studentId);
        if (status.HasValue) query = query.Where(x => x.Status == status.Value);
        if (from.HasValue) query = query.Where(x => x.EndAt > from.Value);
        if (to.HasValue) query = query.Where(x => x.StartAt < to.Value);
        var rows = await query.OrderByDescending(x => x.StartAt).ThenBy(x => x.Id)
            .Skip(Page<HistoryItem>.Offset(page)).Take(Page<HistoryItem>.Size + 1).ToListAsync(ct);
        return Page<HistoryItem>.From(rows, page);
    }

    public async Task<Page<ActivityRegistration>> ActivityRegistrationsAsync(Guid activityId, int page, CancellationToken ct)
    {
        var rows = await (from registration in db.Registrations
                          join student in db.Students on registration.StudentId equals student.Id
                          join attendance in db.Attendances on registration.Id equals attendance.RegistrationId into attendances
                          from attendance in attendances.DefaultIfEmpty()
                          join result in db.Results on registration.Id equals result.RegistrationId into results
                          from result in results.DefaultIfEmpty()
                          where registration.ActivityId == activityId
                          orderby registration.RegisteredAt, registration.Id
                          select new ActivityRegistration(registration.Id, student.StudentCode, student.FullName, student.ClassName,
                              registration.RegisteredAt, registration.Status, (AttendanceStatus?)attendance.Status,
                              result.RecognizedHours, result.RecognizedSessions))
            .Skip(Page<ActivityRegistration>.Offset(page)).Take(Page<ActivityRegistration>.Size + 1).ToListAsync(ct);
        return Page<ActivityRegistration>.From(rows, page);
    }

    public Task<LaborRegistration?> FindRegistrationAsync(Guid activityId, Guid id, CancellationToken ct) =>
        db.Registrations.SingleOrDefaultAsync(x => x.ActivityId == activityId && x.Id == id, ct);

    public Task<Attendance?> FindAttendanceAsync(Guid registrationId, CancellationToken ct) =>
        db.Attendances.SingleOrDefaultAsync(x => x.RegistrationId == registrationId, ct);

    public Task<LaborResult?> FindResultAsync(Guid registrationId, CancellationToken ct) =>
        db.Results.SingleOrDefaultAsync(x => x.RegistrationId == registrationId, ct);

    public Task AddAttendanceAsync(Attendance attendance, CancellationToken ct)
    {
        db.Attendances.Add(attendance);
        return Task.CompletedTask;
    }

    public Task AddResultAsync(LaborResult result, CancellationToken ct)
    {
        db.Results.Add(result);
        return Task.CompletedTask;
    }

    public async Task<LaborTotals> GetTotalsAsync(Guid studentId, CancellationToken ct)
    {
        var totals = await (from registration in db.Registrations
                            join result in db.Results on registration.Id equals result.RegistrationId
                            where registration.StudentId == studentId && registration.Status == RegistrationStatus.Completed
                            group result by registration.StudentId into matches
                            select new LaborTotals(matches.Sum(x => x.RecognizedSessions == null ? x.RecognizedHours : null) ?? 0,
                                matches.Count(), matches.Sum(x => (long?)x.RecognizedSessions) ?? 0))
            .SingleOrDefaultAsync(ct);
        return totals ?? new LaborTotals(0, 0, 0);
    }

    public async Task<StudentDashboard> StudentDashboardAsync(Guid studentId, DateTimeOffset now, CancellationToken ct)
    {
        var totals = await GetTotalsAsync(studentId, ct);
        var registrations = await db.Registrations.CountAsync(x => x.StudentId == studentId, ct);
        var upcomingQuery = History(studentId).Where(x => x.Status == RegistrationStatus.Registered && x.StartAt > now);
        var upcomingCount = await upcomingQuery.CountAsync(ct);
        var upcoming = await upcomingQuery.OrderBy(x => x.StartAt).ThenBy(x => x.Id).Take(10).ToListAsync(ct);
        return new(totals.TotalRecognizedHours, totals.CompletedCount, registrations, upcomingCount, upcoming,
            totals.TotalRecognizedSessions);
    }

    public async Task<AdminDashboard> AdminDashboardAsync(DateTimeOffset now, CancellationToken ct)
    {
        var students = await db.Students.CountAsync(ct);
        var activities = await db.Activities.CountAsync(ct);
        var registrations = await db.Registrations.CountAsync(ct);
        var completed = await db.Registrations.CountAsync(x => x.Status == RegistrationStatus.Completed, ct);
        var recent = await ActivityRepository.WithCounts(db.Activities.AsNoTracking()
            .OrderByDescending(x => x.CreatedAt).ThenBy(x => x.Id).Take(6), db).ToListAsync(ct);
        return new(students, activities, registrations, completed,
            recent.Select(x => ActivityService.Describe(x.Activity, x.Count, now)).ToArray());
    }

    private IQueryable<HistoryItem> History(Guid studentId) =>
        from registration in db.Registrations
        join activity in db.Activities on registration.ActivityId equals activity.Id
        join attendance in db.Attendances on registration.Id equals attendance.RegistrationId into attendances
        from attendance in attendances.DefaultIfEmpty()
        join result in db.Results on registration.Id equals result.RegistrationId into results
        from result in results.DefaultIfEmpty()
        where registration.StudentId == studentId
        select new HistoryItem
        {
            Id = registration.Id,
            ActivityId = activity.Id,
            Title = activity.Title,
            Location = activity.Location,
            StartAt = activity.StartAt,
            EndAt = activity.EndAt,
            RegisteredAt = registration.RegisteredAt,
            Status = registration.Status,
            Attendance = (AttendanceStatus?)attendance.Status,
            RecognizedHours = result.RecognizedHours,
            RecognizedSessions = result.RecognizedSessions
        };
}
