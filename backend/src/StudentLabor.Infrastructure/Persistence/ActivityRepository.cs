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
        DateTimeOffset now, DateTimeOffset? from, DateTimeOffset? to, CancellationToken ct)
    {
        var activities = db.Activities.AsNoTracking().AsQueryable();
        if (publishedOnly) activities = activities.Where(x => x.Status != ActivityStatus.Draft);
        if (filter.Status.HasValue) activities = activities.Where(x => x.Status == filter.Status.Value);
        if (from.HasValue) activities = activities.Where(x => x.EndAt > from.Value);
        if (to.HasValue) activities = activities.Where(x => x.StartAt < to.Value);
        if (!string.IsNullOrEmpty(filter.Search))
        {
            var pattern = PostgresSearch.Pattern(filter.Search);
            activities = activities.Where(x => EF.Functions.ILike(x.Title, pattern, "\\"));
        }

        var rows = WithCounts(availableOnly ? OpenForRegistration(activities, now) : activities, db);
        if (availableOnly) rows = rows.Where(x => x.Count < x.Activity.Capacity);

        var page = await rows.OrderBy(x => x.Activity.StartAt < now)
            .ThenBy(x => x.Activity.StartAt >= now ? x.Activity.StartAt : DateTimeOffset.MaxValue)
            .ThenByDescending(x => x.Activity.StartAt).ThenBy(x => x.Activity.Id)
            .Skip(Page<ActivityDto>.Offset(filter.Page)).Take(Page<ActivityDto>.Size + 1).ToListAsync(ct);
        return Page<ActivityDto>.From(page.Select(x => ActivityService.Describe(x.Activity, x.Count, now)).ToList(), filter.Page);
    }

    public Task AddActivityAsync(LaborActivity activity, CancellationToken ct)
    {
        db.Activities.Add(activity);
        return Task.CompletedTask;
    }

    public Task<int> CountRegistrationsAsync(Guid activityId, CancellationToken ct) =>
        db.Registrations.CountAsync(x => x.ActivityId == activityId, ct);

    public Task<int> CountUnresolvedAsync(Guid activityId, CancellationToken ct) =>
        db.Registrations.CountAsync(x => x.ActivityId == activityId && x.Status == RegistrationStatus.Registered, ct);

    public async Task<OpenActivityCounts> CountOpenAsync(DateTimeOffset now, CancellationToken ct)
    {
        var counts = await WithCounts(OpenForRegistration(db.Activities, now), db).GroupBy(_ => 1)
            .Select(group => new OpenActivityCounts(group.Count(), group.Count(row => row.Count < row.Activity.Capacity)))
            .SingleOrDefaultAsync(ct);
        return counts ?? new OpenActivityCounts(0, 0);
    }

    private static IQueryable<LaborActivity> OpenForRegistration(IQueryable<LaborActivity> activities, DateTimeOffset now) =>
        activities.Where(activity => activity.Status == ActivityStatus.Open && activity.StartAt > now);

    public async Task ApplySessionsToLegacyResultsAsync(Guid activityId, int sessions, CancellationToken ct)
    {
        var registrations = db.Registrations
            .Where(x => x.ActivityId == activityId && x.Status == RegistrationStatus.Completed)
            .Select(x => x.Id);
        await db.Results.Where(x => x.RecognizedHours != null && x.RecognizedSessions == null &&
                registrations.Contains(x.RegistrationId))
            .ExecuteUpdateAsync(set => set.SetProperty(x => x.RecognizedSessions, (int?)sessions), ct);
    }

    internal static IQueryable<ActivityCount> WithCounts(IQueryable<LaborActivity> activities, LaborDbContext db) =>
        activities.Select(activity => new ActivityCount { Activity = activity, Count = db.Registrations.Count(r => r.ActivityId == activity.Id) });

    internal sealed record ActivityCount
    {
        public required LaborActivity Activity { get; init; }
        public int Count { get; init; }
    }
}
