using Microsoft.EntityFrameworkCore;
using StudentLabor.Application.Features.Activities;
using StudentLabor.Application.Features.Recommendations;
using StudentLabor.Domain;

namespace StudentLabor.Infrastructure.Persistence;

public sealed class RecommendationRepository(LaborDbContext db) : IRecommendationRepository
{
    public async Task<IReadOnlyList<ActivityDto>> CandidatesAsync(Guid studentId, DateTimeOffset from,
        DateTimeOffset to, DateTimeOffset now, int limit, CancellationToken ct)
    {
        var activeRegistrations = RegistrationRepository.NotCancelled(db);
        var available = ActivityRepository.OpenForRegistration(db.Activities.AsNoTracking(), now);
        var eligible = ActivityRepository.OutsidePriorityWindow(
            ActivityRepository.ForParticipant(available, db.Students, studentId), db.Students, studentId, now);
        var activities = eligible.Where(activity =>
            activity.StartAt >= from && activity.EndAt <= to &&
            !activeRegistrations.Any(r => r.StudentId == studentId && r.ActivityId == activity.Id) &&
            !db.Registrations.Any(r => r.StudentId == studentId && r.Status == RegistrationStatus.Registered &&
                db.Activities.Any(booked => booked.Id == r.ActivityId && booked.EndAt > now &&
                    booked.StartAt < activity.EndAt && activity.StartAt < booked.EndAt)));
        var rows = await ActivityRepository.WithCounts(activities, db).Where(x => x.Count < x.Activity.Capacity)
            .OrderBy(x => x.Activity.StartAt).ThenBy(x => x.Activity.Id)
            .Take(Math.Clamp(limit, 1, RecommendationService.CandidateLimit)).ToListAsync(ct);
        return rows.Select(x => ActivityService.Describe(x.Activity, x.Count, now)).ToArray();
    }
}
