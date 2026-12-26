using StudentLabor.Application.Features.Notifications;
using StudentLabor.Domain;

namespace StudentLabor.Application.Features.Reminders;

/// <summary>
/// DEMO lead time (docs/08, 8.1): two days, so a reminded student still has a day to cancel before
/// the 24-hour self-cancellation deadline.
/// </summary>
public sealed record ReminderPolicy(int LeadHours = 48);

public sealed record ReminderCandidate(Guid UserId, Guid ActivityId, string Title, string Location, DateTimeOffset StartAt);

public interface IReminderRepository
{
    /// <summary>
    /// Active registrations of published activities with now &lt; start &lt;= now + lead, made at least one lead
    /// time before the start, whose student has not been reminded about that activity yet.
    /// </summary>
    Task<IReadOnlyList<ReminderCandidate>> FindDueAsync(DateTimeOffset now, TimeSpan lead, CancellationToken ct);
}

public sealed class ReminderService(IReminderRepository repository, NotificationService notifications,
    TimeProvider clock, ReminderPolicy policy)
{
    public async Task<int> SendDueAsync(CancellationToken ct)
    {
        var due = await repository.FindDueAsync(clock.GetUtcNow(), TimeSpan.FromHours(policy.LeadHours), ct);
        foreach (var activity in due.GroupBy(x => x.ActivityId))
        {
            var first = activity.First();
            var start = first.StartAt.ToOffset(LaborCalendar.LocalOffset);
            await notifications.NotifyUsersAsync(activity.Select(x => x.UserId), NotificationType.ActivityReminder,
                "Sắp đến buổi lao động",
                $"Đợt \"{first.Title}\" bắt đầu lúc {start:HH:mm} ngày {start:dd/MM/yyyy} tại {first.Location}.",
                "activity", first.ActivityId, ct);
        }
        return due.Count;
    }
}
