using Microsoft.EntityFrameworkCore;
using StudentLabor.Application;
using StudentLabor.Application.Features.Activities;
using StudentLabor.Application.Features.Identity;
using StudentLabor.Application.Features.Registrations;
using StudentLabor.Domain;

namespace StudentLabor.Infrastructure.Persistence;

public sealed class RegistrationRepository(LaborDbContext db) : IRegistrationRepository, ILaborResultsReader
{
    public Task<bool> StudentExistsAsync(Guid studentId, CancellationToken ct) =>
        db.Students.AnyAsync(x => x.Id == studentId, ct);

    public async Task<bool> LockStudentAsync(Guid studentId, CancellationToken ct) =>
        (await db.Students.FromSqlInterpolated($"""SELECT * FROM students WHERE "Id" = {studentId} FOR UPDATE""")
            .AsNoTracking().ToListAsync(ct)).Count > 0;

    public async Task<IReadOnlyList<Student>> LockStudentsByCodesAsync(string[] codes, CancellationToken ct) =>
        await db.Students.FromSqlInterpolated(
            $"""SELECT * FROM students WHERE "StudentCode" = ANY ({codes}) ORDER BY "Id" FOR UPDATE""")
            .AsNoTracking().ToListAsync(ct);

    public Task<bool> AlreadyRegisteredAsync(Guid activityId, Guid studentId, CancellationToken ct) =>
        NotCancelled(db).AnyAsync(x => x.ActivityId == activityId && x.StudentId == studentId, ct);

    public Task<bool> HasCancellationNoticeAsync(Guid activityId, Guid studentId, CancellationToken ct) =>
        db.Registrations.AnyAsync(x => x.ActivityId == activityId && x.StudentId == studentId && x.CancelledByActivity, ct);

    // Only the student's latest registration in the activity counts, so an organizer restore lifts the block.
    public Task<bool> WasRemovedAsync(Guid activityId, Guid studentId, CancellationToken ct) =>
        db.Registrations.Where(x => x.ActivityId == activityId && x.StudentId == studentId)
            .OrderByDescending(x => x.RegisteredAt).ThenBy(x => x.RemovedBy != null)
            .Select(x => x.RemovedBy != null).FirstOrDefaultAsync(ct);

    public Task<Guid?> FindRegistrationStudentAsync(Guid activityId, Guid registrationId, CancellationToken ct) =>
        db.Registrations.AsNoTracking().Where(x => x.ActivityId == activityId && x.Id == registrationId)
            .Select(x => (Guid?)x.StudentId).SingleOrDefaultAsync(ct);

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
        DateTimeOffset? from, DateTimeOffset? to, CancellationToken ct, HistoryView? view, DateTimeOffset now)
    {
        var query = History(studentId);
        var completed = CompletedRegistrations();
        query = view switch
        {
            HistoryView.Participations => query.Where(x => x.Status != RegistrationStatus.Cancelled),
            HistoryView.Upcoming => Upcoming(query, now),
            HistoryView.Completed => query.Where(x => completed.Any(r => r.Id == x.Id)),
            HistoryView.Credited => query.Where(x => x.RecognizedSessions > 0),
            _ => query
        };
        if (status.HasValue) query = query.Where(x => x.Status == status.Value);
        if (from.HasValue) query = query.Where(x => x.EndAt > from.Value);
        if (to.HasValue) query = query.Where(x => x.StartAt < to.Value);
        var ordered = view == HistoryView.Upcoming ? query.OrderBy(x => x.StartAt) : query.OrderByDescending(x => x.StartAt);
        var rows = await ordered.ThenBy(x => x.Id)
            .Skip(Page<HistoryItem>.Offset(page)).Take(Page<HistoryItem>.Size + 1).ToListAsync(ct);
        return Page<HistoryItem>.From(rows, page);
    }

    public async Task<Page<HistoryItem>> ReviewedHistoryAsync(Guid studentId, RegistrationStatus? status, int page,
        CancellationToken ct)
    {
        // Lọc trước, chia trang sau.
        var query = History(studentId).Where(x => db.ParticipationReviews.Any(r => r.RegistrationId == x.Id));
        if (status.HasValue) query = query.Where(x => x.Status == status.Value);
        var rows = await query
            .OrderByDescending(x => x.StartAt).ThenBy(x => x.Id)
            .Skip(Page<HistoryItem>.Offset(page)).Take(Page<HistoryItem>.Size + 1).ToListAsync(ct);
        return Page<HistoryItem>.From(rows, page);
    }

    public async Task<ReviewSummary> ReviewSummaryAsync(Guid studentId, CancellationToken ct)
    {
        var summary = await (from review in db.ParticipationReviews
                             join registration in db.Registrations on review.RegistrationId equals registration.Id
                             where registration.StudentId == studentId
                             group review by registration.StudentId into reviews
                             select new ReviewSummary(reviews.Count(), reviews.Average(x => (decimal)x.Rating)))
            .SingleOrDefaultAsync(ct);
        return summary ?? new ReviewSummary(0, null);
    }

    public async Task<Page<ActivityRegistration>> ActivityRegistrationsAsync(Guid activityId, int page,
        DateTimeOffset? checkedInAfter, CancellationToken ct)
    {
        var rows = await (from registration in db.Registrations
                          join student in db.Students on registration.StudentId equals student.Id
                          join attendance in db.Attendances on registration.Id equals attendance.RegistrationId into attendances
                          from attendance in attendances.DefaultIfEmpty()
                          join result in db.Results on registration.Id equals result.RegistrationId into results
                          from result in results.DefaultIfEmpty()
                          join review in db.ParticipationReviews on registration.Id equals review.RegistrationId into reviews
                          from review in reviews.DefaultIfEmpty()
                          join fix in EffectiveCorrections() on registration.Id equals fix.RegistrationId into fixes
                          from fix in fixes.DefaultIfEmpty()
                          where registration.ActivityId == activityId &&
                              (checkedInAfter == null || attendance.CheckedInAt > checkedInAfter)
                          orderby registration.RegisteredAt, registration.Id
                          select new ActivityRegistration(registration.Id, student.StudentCode, student.FullName, student.ClassName,
                              registration.RegisteredAt, registration.Status,
                              fix != null ? (AttendanceStatus?)fix.NewAttendance : (AttendanceStatus?)attendance.Status,
                              result.RecognizedHours, fix != null ? (decimal?)fix.NewSessions : result.RecognizedSessions, registration.CancelledAt,
                              attendance.CheckedInAt, attendance.CheckedOutAt, fix != null ? "Điều chỉnh: " + fix.Reason : result.RecognitionReason,
                              registration.AssignedBy != null, registration.RemovalReason, registration.WorkArea, false,
                              registration.IsAreaLeader, review == null ? null :
                                  new ParticipationReviewDto(review.Rating, review.Comment, review.ReviewedAt), false,
                              (LocationCheckStatus?)attendance.CheckInLocationStatus, attendance.CheckInDistanceMeters,
                              attendance.CheckInAccuracyMeters, (LocationCheckStatus?)attendance.CheckOutLocationStatus,
                              attendance.CheckOutDistanceMeters, attendance.CheckOutAccuracyMeters, student.Id))
            .Skip(Page<ActivityRegistration>.Offset(page)).Take(Page<ActivityRegistration>.Size + 1).ToListAsync(ct);
        return Page<ActivityRegistration>.From(rows, page);
    }

    public Task<LaborRegistration?> FindRegistrationAsync(Guid activityId, Guid id, CancellationToken ct) =>
        db.Registrations.SingleOrDefaultAsync(x => x.ActivityId == activityId && x.Id == id, ct);

    public Task<LaborRegistration?> FindActiveRegistrationAsync(Guid activityId, Guid studentId, CancellationToken ct) =>
        NotCancelled(db).SingleOrDefaultAsync(x => x.ActivityId == activityId && x.StudentId == studentId, ct);

    public Task<Attendance?> FindAttendanceAsync(Guid registrationId, CancellationToken ct) =>
        db.Attendances.SingleOrDefaultAsync(x => x.RegistrationId == registrationId, ct);

    public async Task<IReadOnlyList<LaborRegistration>> FindUnrecordedRegistrationsAsync(Guid activityId, CancellationToken ct) =>
        await db.Registrations
            .Where(x => x.ActivityId == activityId && x.Status == RegistrationStatus.Registered &&
                !db.Attendances.Any(a => a.RegistrationId == x.Id))
            .OrderBy(x => x.Id).ToListAsync(ct);

    public async Task<IReadOnlyList<LaborRegistration>> FindPresentWithoutResultAsync(Guid activityId, CancellationToken ct) =>
        await db.Registrations
            .Where(x => x.ActivityId == activityId && x.Status == RegistrationStatus.Registered &&
                db.Attendances.Any(a => a.RegistrationId == x.Id && a.Status == AttendanceStatus.Present) &&
                !db.Results.Any(r => r.RegistrationId == x.Id))
            .OrderBy(x => x.Id).ToListAsync(ct);

    public async Task<IReadOnlyList<LaborRegistration>> FindRegistrationsAsync(Guid activityId,
        IReadOnlyCollection<Guid> ids, CancellationToken ct) =>
        await db.Registrations.Where(x => x.ActivityId == activityId && ids.Contains(x.Id)).OrderBy(x => x.Id).ToListAsync(ct);

    public async Task<IReadOnlyList<LaborRegistration>> FindByWorkAreaAsync(Guid activityId, string workArea,
        CancellationToken ct) =>
        await db.Registrations.Where(x => x.ActivityId == activityId && x.WorkArea == workArea &&
                x.Status != RegistrationStatus.Cancelled)
            .OrderBy(x => x.Id).ToListAsync(ct);

    public async Task<IReadOnlyList<(LaborRegistration Registration, LaborResult Result)>> FindWeatherResultsAsync(
        Guid activityId, CancellationToken ct)
    {
        var rows = await (from registration in db.Registrations
                          join result in db.Results on registration.Id equals result.RegistrationId
                          where registration.ActivityId == activityId && result.ByWeather
                          orderby registration.Id
                          select new { registration, result }).ToListAsync(ct);
        return rows.Select(x => (x.registration, x.result)).ToArray();
    }

    public Task<bool> AnyActiveCertificateAsync(IReadOnlyCollection<Guid> studentIds, CancellationToken ct) =>
        db.Certificates.AnyAsync(x => studentIds.Contains(x.StudentId) && x.RevokedAt == null, ct);

    public Task RemoveResultAsync(LaborResult result, CancellationToken ct)
    {
        db.Results.Remove(result);
        return Task.CompletedTask;
    }

    public async Task RemoveCreditAsync(CreditSourceKind kind, Guid sourceId, CancellationToken ct)
    {
        var entry = await db.SessionCredits.SingleOrDefaultAsync(x => x.SourceKind == kind && x.SourceId == sourceId, ct);
        if (entry is not null) db.SessionCredits.Remove(entry);
    }

    public Task FlushAsync(CancellationToken ct) => db.SaveChangesAsync(ct);

    public Task<LaborResult?> FindResultAsync(Guid registrationId, CancellationToken ct) =>
        db.Results.SingleOrDefaultAsync(x => x.RegistrationId == registrationId, ct);

    public Task AddAttendanceAsync(Attendance attendance, CancellationToken ct)
    {
        db.Attendances.Add(attendance);
        return Task.CompletedTask;
    }

    public Task RemoveAttendanceAsync(Attendance attendance, CancellationToken ct)
    {
        db.Attendances.Remove(attendance);
        return Task.CompletedTask;
    }

    public Task AddResultAsync(LaborResult result, CancellationToken ct)
    {
        db.Results.Add(result);
        return Task.CompletedTask;
    }

    public Task AddCreditAsync(SessionCreditEntry entry, CancellationToken ct)
    {
        db.SessionCredits.Add(entry);
        return Task.CompletedTask;
    }

    // Session totals come from the ledger; legacy hours and the completed count still come from results.
    public async Task<LaborTotals> GetTotalsAsync(Guid studentId, CancellationToken ct)
    {
        var sessions = await db.SessionCredits.Where(x => x.StudentId == studentId).SumAsync(x => (decimal?)x.Sessions, ct) ?? 0m;
        var completed = db.Registrations.Where(x => x.StudentId == studentId && x.Status == RegistrationStatus.Completed);
        var hours = await (from registration in completed
                           join result in db.Results on registration.Id equals result.RegistrationId
                           where result.RecognizedSessions == null
                           select result.RecognizedHours).SumAsync(ct) ?? 0;
        var count = await CompletedRegistrations().CountAsync(x => x.StudentId == studentId, ct);
        return new LaborTotals(hours, count, sessions);
    }

    public async Task<StudentDashboard> StudentDashboardAsync(Guid studentId, DateTimeOffset now, CancellationToken ct)
    {
        var totals = await GetTotalsAsync(studentId, ct);
        var registrations = await NotCancelled(db).CountAsync(x => x.StudentId == studentId, ct);
        var upcomingQuery = Upcoming(History(studentId), now);
        var upcomingCount = await upcomingQuery.CountAsync(ct);
        var upcoming = await upcomingQuery.OrderBy(x => x.StartAt).ThenBy(x => x.Id).Take(10).ToListAsync(ct);
        var cancellations = await History(studentId).Where(x => x.ActivityCancellationReason != null)
            .OrderByDescending(x => x.CancelledAt).ThenBy(x => x.Id).Take(5).ToListAsync(ct);
        return new(totals.TotalRecognizedHours, totals.CompletedCount, registrations, upcomingCount, upcoming,
            totals.TotalRecognizedSessions, cancellations);
    }

    public async Task<AdminDashboard> AdminDashboardAsync(DateTimeOffset now, CancellationToken ct)
    {
        var students = await db.Students.CountAsync(ct);
        var activities = await db.Activities.CountAsync(ct);
        var registrations = await NotCancelled(db).CountAsync(ct);
        var completed = await CompletedRegistrations().CountAsync(ct);
        var recent = await ActivityRepository.WithCounts(db.Activities.AsNoTracking()
            .OrderByDescending(x => x.CreatedAt).ThenBy(x => x.Id).Take(6), db).ToListAsync(ct);
        // Same rule as LaborActivity.PhaseAt: compute system-wide counts across all activities.
        var activityStates = await db.Activities.AsNoTracking()
            .Select(x => new { x.Status, x.StartAt, EffectiveEndAt = x.EndedEarlyAt ?? x.EndAt })
            .ToListAsync(ct);
        int draft = 0, open = 0, rosterLocked = 0, inProgress = 0, awaitingResults = 0, completedActivities = 0, cancelled = 0;
        foreach (var item in activityStates)
        {
            switch (item.Status)
            {
                case ActivityStatus.Draft: draft++; break;
                case ActivityStatus.Completed: completedActivities++; break;
                case ActivityStatus.Cancelled: cancelled++; break;
                case var _ when now >= item.EffectiveEndAt: awaitingResults++; break;
                case var _ when now >= item.StartAt: inProgress++; break;
                case ActivityStatus.Open: open++; break;
                default: rosterLocked++; break;
            }
        }
        var phaseCounts = new ActivityPhaseCounts(
            draft, open, rosterLocked, inProgress, awaitingResults, completedActivities, cancelled);
        return new(students, activities, registrations, completed,
            recent.Select(x => ActivityService.Describe(x.Activity, x.Count, now)).ToArray(),
            awaitingResults, 0, phaseCounts);
    }

    private static IQueryable<HistoryItem> Upcoming(IQueryable<HistoryItem> items, DateTimeOffset now) =>
        items.Where(x => x.Status == RegistrationStatus.Registered && x.StartAt > now);

    // Both dashboards and their detail lists count legacy results and the latest approved correction.
    private IQueryable<LaborRegistration> CompletedRegistrations()
    {
        var fixes = EffectiveCorrections();
        return db.Registrations.Where(x => x.Status == RegistrationStatus.Completed && (
            fixes.Any(c => c.RegistrationId == x.Id && c.NewSessions > 0) ||
            (!fixes.Any(c => c.RegistrationId == x.Id) && db.Results.Any(r =>
                r.RegistrationId == x.Id && (r.RecognizedSessions == null || r.RecognizedSessions > 0)))));
    }

    public async Task<Page<DashboardRegistration>> DashboardRegistrationsAsync(bool completedOnly, int page, CancellationToken ct)
    {
        var completed = CompletedRegistrations();
        var registrations = completedOnly ? completed : NotCancelled(db);
        var rows = await (from item in registrations
                          join student in db.Students on item.StudentId equals student.Id
                          join activity in db.Activities on item.ActivityId equals activity.Id
                          orderby item.RegisteredAt descending, item.Id
                          select new DashboardRegistration(item.Id, student.Id, student.StudentCode, student.FullName,
                              activity.Id, activity.Title, item.RegisteredAt, item.Status,
                              !completedOnly && item.Status == RegistrationStatus.Completed && !completed.Any(r => r.Id == item.Id)))
            .Skip(Page<DashboardRegistration>.Offset(page)).Take(Page<DashboardRegistration>.Size + 1).ToListAsync(ct);
        return Page<DashboardRegistration>.From(rows, page);
    }

    private IQueryable<AttendanceCorrection> EffectiveCorrections() =>
        db.Corrections.Where(x => x.Status == CorrectionStatus.Approved && !db.Corrections.Any(n =>
            n.RegistrationId == x.RegistrationId && n.Status == CorrectionStatus.Approved && n.DecidedAt > x.DecidedAt));

    private IQueryable<HistoryItem> History(Guid studentId) =>
        from registration in db.Registrations
        join activity in db.Activities on registration.ActivityId equals activity.Id
        join attendance in db.Attendances on registration.Id equals attendance.RegistrationId into attendances
        from attendance in attendances.DefaultIfEmpty()
        join result in db.Results on registration.Id equals result.RegistrationId into results
        from result in results.DefaultIfEmpty()
        join review in db.ParticipationReviews on registration.Id equals review.RegistrationId into reviews
        from review in reviews.DefaultIfEmpty()
        join fix in EffectiveCorrections() on registration.Id equals fix.RegistrationId into fixes
        from fix in fixes.DefaultIfEmpty()
        where registration.StudentId == studentId
        select new HistoryItem
        {
            Id = registration.Id,
            ActivityId = activity.Id,
            Title = activity.Title,
            Location = activity.Location,
            StartAt = activity.StartAt,
            EndAt = activity.EndAt,
            CreditSessions = activity.CreditSessions,
            RegisteredAt = registration.RegisteredAt,
            CancelledAt = registration.CancelledAt,
            IsAssigned = registration.AssignedBy != null,
            ActivityCancellationReason = registration.CancelledByActivity ? activity.CancellationReason : null,
            RemovalReason = registration.RemovalReason,
            WorkArea = registration.WorkArea,
            IsAreaLeader = registration.IsAreaLeader,
            Status = registration.Status,
            Review = review == null ? null : new ParticipationReviewDto(review.Rating, review.Comment, review.ReviewedAt),
            Attendance = fix != null ? (AttendanceStatus?)fix.NewAttendance : (AttendanceStatus?)attendance.Status,
            CheckedInAt = attendance.CheckedInAt,
            CheckedOutAt = attendance.CheckedOutAt,
            RecognizedHours = result.RecognizedHours,
            RecognizedSessions = fix != null ? (decimal?)fix.NewSessions : result.RecognizedSessions,
            RecognitionReason = fix != null ? "Điều chỉnh: " + fix.Reason : result.RecognitionReason
        };

    internal static IQueryable<LaborRegistration> NotCancelled(LaborDbContext db) =>
        db.Registrations.Where(registration => registration.Status != RegistrationStatus.Cancelled);
}
