using Microsoft.EntityFrameworkCore;
using StudentLabor.Application;
using StudentLabor.Application.Features.Audit;
using StudentLabor.Application.Features.Corrections;
using StudentLabor.Application.Features.Reminders;
using StudentLabor.Domain;

namespace StudentLabor.Infrastructure.Persistence;

public sealed class AuditRepository(LaborDbContext db) : IAuditRepository
{
    public Task AddAsync(AuditLog entry, CancellationToken ct)
    {
        db.AuditLogs.Add(entry);
        return Task.CompletedTask;
    }

    public async Task<Page<AuditRow>> ListAsync(Guid? actorId, string? category, DateTimeOffset? from,
        DateTimeOffset? before, int page, CancellationToken ct)
    {
        var query = db.AuditLogs.AsNoTracking().AsQueryable();
        if (actorId is not null) query = query.Where(x => x.ActorId == actorId);
        if (!string.IsNullOrWhiteSpace(category)) query = query.Where(x => x.Category == category);
        if (from is not null) query = query.Where(x => x.At >= from);
        if (before is not null) query = query.Where(x => x.At < before);
        var rows = await (from log in query
                          join user in db.Users on log.ActorId equals user.Id
                          orderby log.At descending, log.Id
                          select new AuditRow(log.Id, log.At, log.ActorId, user.Username, log.Category, log.Action,
                              log.TargetType, log.TargetId,
                              log.TargetType == "activity"
                                  ? db.Activities.Where(a => a.Id == log.TargetId).Select(a => a.Title).FirstOrDefault()
                                  : log.TargetType == "student"
                                      ? db.Students.Where(s => s.Id == log.TargetId).Select(s => s.StudentCode + " · " + s.FullName).FirstOrDefault()
                                      : log.TargetType == "registration"
                                          ? (from r in db.Registrations
                                             join s in db.Students on r.StudentId equals s.Id
                                             join a in db.Activities on r.ActivityId equals a.Id
                                             where r.Id == log.TargetId
                                             select s.StudentCode + " · " + s.FullName + " · " + a.Title).FirstOrDefault()
                                          : log.TargetType == "correction"
                                              ? (from c in db.Corrections
                                                 join s in db.Students on c.StudentId equals s.Id
                                                 join a in db.Activities on c.ActivityId equals a.Id
                                                 where c.Id == log.TargetId
                                                 select s.StudentCode + " · " + s.FullName + " · " + a.Title).FirstOrDefault()
                                              : log.TargetType == "faculty"
                                                  ? db.Faculties.Where(f => f.Id == log.TargetId).Select(f => f.Name).FirstOrDefault()
                                                  : log.TargetType == "class"
                                                      ? (from c in db.AcademicClasses
                                                         join f in db.Faculties on c.FacultyId equals f.Id
                                                         where c.Id == log.TargetId
                                                         select c.Name + " · " + f.Name).FirstOrDefault()
                                                      : log.TargetType == "notice"
                                                          ? db.Notices.Where(n => n.Id == log.TargetId).Select(n => n.Title).FirstOrDefault()
                                                          : null,
                              log.Reason))
            .Skip(Page<AuditRow>.Offset(page)).Take(Page<AuditRow>.Size + 1).ToListAsync(ct);
        return Page<AuditRow>.From(rows, page);
    }

    public async Task<IReadOnlyList<AuditActor>> ActorsAsync(CancellationToken ct) =>
        await db.Users.AsNoTracking().Where(x => x.Role == UserRole.Admin).OrderBy(x => x.Username)
            .Select(x => new AuditActor(x.Id, x.Username)).ToListAsync(ct);
}

public sealed class CorrectionRepository(LaborDbContext db) : ICorrectionRepository
{
    public async Task<CorrectionTarget?> FindTargetAsync(Guid activityId, Guid registrationId, CancellationToken ct)
    {
        var registration = await db.Registrations.SingleOrDefaultAsync(
            x => x.Id == registrationId && x.ActivityId == activityId, ct);
        if (registration is null) return null;
        var activity = await db.Activities.SingleAsync(x => x.Id == activityId, ct);
        var latest = await db.Corrections.AsNoTracking()
            .Where(x => x.RegistrationId == registrationId && x.Status == CorrectionStatus.Approved)
            .OrderByDescending(x => x.DecidedAt).FirstOrDefaultAsync(ct);
        var result = await db.Results.AsNoTracking().SingleOrDefaultAsync(x => x.RegistrationId == registrationId, ct);
        var attendance = await db.Attendances.AsNoTracking().SingleOrDefaultAsync(x => x.RegistrationId == registrationId, ct);
        return new(activity, registration, latest?.NewAttendance ?? attendance?.Status,
            latest?.NewSessions ?? result?.RecognizedSessions ?? 0m,
            latest is null && result is { RecognizedSessions: null, RecognizedHours: not null });
    }

    public Task<bool> HasPendingAsync(Guid registrationId, CancellationToken ct) =>
        db.Corrections.AnyAsync(x => x.RegistrationId == registrationId && x.Status == CorrectionStatus.Pending, ct);

    public Task AddAsync(AttendanceCorrection correction, CancellationToken ct)
    {
        db.Corrections.Add(correction);
        return Task.CompletedTask;
    }

    public Task<Guid?> FindStudentIdAsync(Guid correctionId, CancellationToken ct) =>
        db.Corrections.AsNoTracking().Where(x => x.Id == correctionId).Select(x => (Guid?)x.StudentId).SingleOrDefaultAsync(ct);

    public Task<AttendanceCorrection?> FindAsync(Guid correctionId, CancellationToken ct) =>
        db.Corrections.SingleOrDefaultAsync(x => x.Id == correctionId, ct);

    public Task AddCreditAsync(SessionCreditEntry entry, CancellationToken ct)
    {
        db.SessionCredits.Add(entry);
        return Task.CompletedTask;
    }

    public Task FlushAsync(CancellationToken ct) => db.SaveChangesAsync(ct);

    public Task<CorrectionDto> DescribeAsync(Guid correctionId, CancellationToken ct) =>
        Rows(db.Corrections.Where(x => x.Id == correctionId)).SingleAsync(ct);

    public async Task<Page<CorrectionDto>> ListAsync(CorrectionStatus? status, Guid? activityId, int page, CancellationToken ct)
    {
        var query = db.Corrections.AsQueryable();
        if (status is not null) query = query.Where(x => x.Status == status);
        if (activityId is not null) query = query.Where(x => x.ActivityId == activityId);
        var rows = await Rows(query).Skip(Page<CorrectionDto>.Offset(page)).Take(Page<CorrectionDto>.Size + 1).ToListAsync(ct);
        return Page<CorrectionDto>.From(rows, page);
    }

    private IQueryable<CorrectionDto> Rows(IQueryable<AttendanceCorrection> source) =>
        from slip in source.AsNoTracking()
        join activity in db.Activities on slip.ActivityId equals activity.Id
        join student in db.Students on slip.StudentId equals student.Id
        join creator in db.Users on slip.CreatedBy equals creator.Id
        orderby slip.CreatedAt descending, slip.Id
        select new CorrectionDto(slip.Id, slip.ActivityId, activity.Title, slip.RegistrationId, student.StudentCode,
            student.FullName, slip.NewAttendance, slip.OldSessions, slip.NewSessions, slip.Reason, slip.Status,
            slip.CreatedBy, creator.Username, slip.CreatedAt,
            db.Users.Where(u => u.Id == slip.DecidedBy).Select(u => u.Username).FirstOrDefault(),
            slip.DecidedAt, slip.DecisionReason);
}

public sealed class ReminderRepository(LaborDbContext db) : IReminderRepository
{
    public async Task<IReadOnlyList<ReminderCandidate>> FindDueAsync(DateTimeOffset now, TimeSpan lead, CancellationToken ct)
    {
        var until = now + lead;
        var rows = await (from registration in db.Registrations.AsNoTracking()
                          join activity in db.Activities on registration.ActivityId equals activity.Id
                          join student in db.Students on registration.StudentId equals student.Id
                          where registration.Status == RegistrationStatus.Registered &&
                              (activity.Status == ActivityStatus.Open || activity.Status == ActivityStatus.Closed) &&
                              activity.StartAt > now && activity.StartAt <= until &&
                              !db.Notifications.Any(n => n.UserId == student.UserId &&
                                  n.Type == NotificationType.ActivityReminder && n.ReferenceId == activity.Id)
                          select new
                          {
                              student.UserId, ActivityId = activity.Id, activity.Title, activity.Location,
                              activity.StartAt, registration.RegisteredAt
                          }).ToListAsync(ct);
        // Students who registered inside the lead window have just seen the schedule.
        return rows.Where(x => x.RegisteredAt <= x.StartAt - lead)
            .Select(x => new ReminderCandidate(x.UserId, x.ActivityId, x.Title, x.Location, x.StartAt)).ToArray();
    }
}
