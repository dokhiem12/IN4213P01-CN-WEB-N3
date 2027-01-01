using Microsoft.EntityFrameworkCore;
using StudentLabor.Application;
using StudentLabor.Application.Features.Activities;
using StudentLabor.Domain;

namespace StudentLabor.Infrastructure.Persistence;

public sealed class ActivityRepository(LaborDbContext db) : IActivityRepository
{
    public async Task<LaborActivity?> FindActivityAsync(Guid id, bool lockRow, CancellationToken ct)
    {
        if (!lockRow) return await db.Activities.AsNoTracking().SingleOrDefaultAsync(x => x.Id == id, ct);

        // Execute the lock directly so EF cannot apply a different locking clause or load earlier data.
        var rows = await db.Activities.FromSqlInterpolated(
            $"""SELECT * FROM labor_activities WHERE "Id" = {id} FOR UPDATE""").ToListAsync(ct);
        return rows.SingleOrDefault();
    }

    public async Task<Page<ActivityDto>> ListActivitiesAsync(ActivityFilter filter, bool publishedOnly, bool availableOnly,
        DateTimeOffset now, DateTimeOffset? from, DateTimeOffset? to, Guid? eligibleStudentId, CancellationToken ct,
        StudentViewerContext? viewer = null)
    {
        var activities = db.Activities.AsNoTracking().AsQueryable();
        if (publishedOnly) activities = activities.Where(x => x.Status != ActivityStatus.Draft);
        if (filter.Status.HasValue) activities = activities.Where(x => x.Status == filter.Status.Value);
        if (filter.Phase.HasValue)
        {
            activities = filter.Phase.Value switch
            {
                ActivityPhase.Draft => activities.Where(x => x.Status == ActivityStatus.Draft),
                ActivityPhase.Completed => activities.Where(x => x.Status == ActivityStatus.Completed),
                ActivityPhase.Cancelled => activities.Where(x => x.Status == ActivityStatus.Cancelled),
                ActivityPhase.AwaitingResults => activities.Where(x =>
                    (x.Status == ActivityStatus.Open || x.Status == ActivityStatus.Closed) &&
                    (x.EndedEarlyAt ?? x.EndAt) <= now),
                ActivityPhase.InProgress => activities.Where(x =>
                    (x.Status == ActivityStatus.Open || x.Status == ActivityStatus.Closed) &&
                    x.StartAt <= now && (x.EndedEarlyAt ?? x.EndAt) > now),
                ActivityPhase.Open => activities.Where(x =>
                    x.Status == ActivityStatus.Open && x.StartAt > now),
                ActivityPhase.RosterLocked => activities.Where(x =>
                    x.Status == ActivityStatus.Closed && x.StartAt > now),
                _ => activities
            };
        }
        if (from.HasValue) activities = activities.Where(x => x.EndAt > from.Value);
        if (to.HasValue) activities = activities.Where(x => x.StartAt < to.Value);
        if (!string.IsNullOrEmpty(filter.Search))
        {
            var pattern = PostgresSearch.Pattern(filter.Search);
            activities = activities.Where(x => EF.Functions.ILike(x.Title, pattern, "\\"));
        }

        if (eligibleStudentId is Guid studentId)
        {
            activities = ForParticipant(activities, db.Students, studentId);
            if (availableOnly) activities = OutsidePriorityWindow(activities, db.Students, studentId, now);
        }
        var rows = WithCounts(availableOnly ? OpenForRegistration(activities, now) : activities, db);
        if (availableOnly) rows = rows.Where(x => x.Count < x.Activity.Capacity);

        var ordered = publishedOnly
            ? rows.OrderByDescending(x =>
                    x.Activity.Status == ActivityStatus.Open &&
                    x.Activity.StartAt > now &&
                    x.Activity.EnrollmentMode != EnrollmentMode.Assigned &&
                    (x.Activity.RegistrationDeadline == null || x.Activity.RegistrationDeadline > now) &&
                    x.Count < x.Activity.Capacity)
                .ThenBy(x => x.Activity.StartAt < now)
                .ThenBy(x => x.Activity.StartAt >= now ? x.Activity.StartAt : DateTimeOffset.MaxValue)
                .ThenByDescending(x => x.Activity.StartAt).ThenBy(x => x.Activity.Id)
            : rows.OrderBy(x => x.Activity.StartAt < now)
                .ThenBy(x => x.Activity.StartAt >= now ? x.Activity.StartAt : DateTimeOffset.MaxValue)
                .ThenByDescending(x => x.Activity.StartAt).ThenBy(x => x.Activity.Id);

        var page = await ordered
            .Skip(Page<ActivityDto>.Offset(filter.Page)).Take(Page<ActivityDto>.Size + 1).ToListAsync(ct);
        var summaries = page.Select(x => ActivityService.Describe(x.Activity, x.Count, now, viewer)).ToList();
        return Page<ActivityDto>.From(publishedOnly
            ? summaries.Select(x => x with { CancellationReason = null }).ToList()
            : summaries, filter.Page);
    }

    public Task AddActivityAsync(LaborActivity activity, CancellationToken ct)
    {
        db.Activities.Add(activity);
        return Task.CompletedTask;
    }

    public async Task<bool> TryRemoveUnreferencedAsync(LaborActivity activity, CancellationToken ct)
    {
        var id = activity.Id;
        if (await HasRegistrationHistoryAsync(id, ct)
            || await db.ClassRequests.AnyAsync(x => x.ActivityId == id, ct)
            || await db.Announcements.AnyAsync(x => x.ActivityId == id, ct)
            || await db.Feedback.AnyAsync(x => x.ActivityId == id, ct))
            return false;

        db.Activities.Remove(activity);
        return true;
    }

    public Task<int> CountRegistrationsAsync(Guid activityId, CancellationToken ct) =>
        RegistrationRepository.NotCancelled(db).CountAsync(x => x.ActivityId == activityId, ct);

    public Task<bool> HasRegistrationHistoryAsync(Guid activityId, CancellationToken ct) =>
        db.Registrations.AnyAsync(x => x.ActivityId == activityId, ct);

    public Task<bool> IsEligibleAsync(Guid activityId, Guid studentId, CancellationToken ct) =>
        ForParticipant(db.Activities, db.Students, studentId).AnyAsync(x => x.Id == activityId, ct);

    public Task<int> CountUnresolvedAsync(Guid activityId, CancellationToken ct) =>
        db.Registrations.CountAsync(x => x.ActivityId == activityId && x.Status == RegistrationStatus.Registered, ct);

    public Task CancelRegistrationsAsync(Guid activityId, DateTimeOffset cancelledAt, CancellationToken ct) =>
        db.Registrations.Where(x => x.ActivityId == activityId && x.Status == RegistrationStatus.Registered)
            .ExecuteUpdateAsync(set => set
                .SetProperty(x => x.Status, RegistrationStatus.Cancelled)
                .SetProperty(x => x.CancelledAt, cancelledAt)
                .SetProperty(x => x.CancelledByActivity, true), ct);

    public async Task<OpenActivityCounts> CountOpenAsync(DateTimeOffset now, CancellationToken ct)
    {
        var counts = await WithCounts(OpenForRegistration(db.Activities, now), db).GroupBy(_ => 1)
            .Select(group => new OpenActivityCounts(group.Count(), group.Count(row => row.Count < row.Activity.Capacity)))
            .SingleOrDefaultAsync(ct);
        return counts ?? new OpenActivityCounts(0, 0);
    }

    internal static IQueryable<LaborActivity> OpenForRegistration(IQueryable<LaborActivity> activities, DateTimeOffset now) =>
        activities.Where(activity => activity.Status == ActivityStatus.Open && activity.StartAt > now &&
            activity.EnrollmentMode != EnrollmentMode.Assigned &&
            (activity.RegistrationDeadline == null || activity.RegistrationDeadline > now));

    internal static IQueryable<LaborActivity> ForParticipant(IQueryable<LaborActivity> activities,
        IQueryable<Student> students, Guid studentId) =>
        activities.Where(activity => students.Any(student => student.Id == studentId &&
            (activity.EligibleFaculty == null || activity.EligibleFaculty.ToUpper() == student.Faculty.ToUpper()) &&
            (activity.EligibleClassName == null || activity.EligibleClassName.ToUpper() == student.ClassName.ToUpper()) &&
            (activity.GenderEligibility == GenderEligibility.All ||
             (activity.GenderEligibility == GenderEligibility.MaleOnly && student.Gender == StudentGender.Male) ||
             (activity.GenderEligibility == GenderEligibility.FemaleOnly && student.Gender == StudentGender.Female))));

    /// <summary>Hides activities still reserved for another class from a student's "can register" lists.</summary>
    internal static IQueryable<LaborActivity> OutsidePriorityWindow(IQueryable<LaborActivity> activities,
        IQueryable<Student> students, Guid studentId, DateTimeOffset now) =>
        activities.Where(activity => activity.PriorityUntil == null || activity.PriorityUntil <= now ||
            students.Any(student => student.Id == studentId &&
                activity.PriorityClassName!.ToUpper() == student.ClassName.ToUpper()));

    public async Task ApplySessionsToLegacyResultsAsync(Guid activityId, int sessions, CancellationToken ct)
    {
        var registrations = db.Registrations
            .Where(x => x.ActivityId == activityId && x.Status == RegistrationStatus.Completed)
            .Select(x => x.Id);
        await db.Results.Where(x => x.RecognizedHours != null && x.RecognizedSessions == null &&
                registrations.Contains(x.RegistrationId))
            .ExecuteUpdateAsync(set => set.SetProperty(x => x.RecognizedSessions, (decimal?)sessions), ct);
        await SessionLedgerSql.BackfillActivityResultsAsync(db, activityId, ct);
    }

    internal static IQueryable<ActivityCount> WithCounts(IQueryable<LaborActivity> activities, LaborDbContext db) =>
        activities.Select(activity => new ActivityCount
        {
            Activity = activity,
            Count = db.Registrations.Count(r => r.ActivityId == activity.Id && r.Status != RegistrationStatus.Cancelled)
        });

    internal sealed record ActivityCount
    {
        public required LaborActivity Activity { get; init; }
        public int Count { get; init; }
    }
}
