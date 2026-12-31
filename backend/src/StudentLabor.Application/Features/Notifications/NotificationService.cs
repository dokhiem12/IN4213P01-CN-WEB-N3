using StudentLabor.Domain;

namespace StudentLabor.Application.Features.Notifications;

public sealed record NotificationDto(
    Guid Id,
    NotificationType Type,
    string Title,
    string Message,
    string? ReferenceType,
    Guid? ReferenceId,
    bool IsRead,
    DateTimeOffset CreatedAt);

public sealed record NotificationPage(
    IReadOnlyList<NotificationDto> Items,
    int PageNumber,
    bool HasMore,
    int UnreadCount);

public sealed record UnreadCountDto(int UnreadCount);

public interface INotificationRepository
{
    Task<Page<NotificationDto>> ListAsync(Guid userId, int page, CancellationToken ct);
    Task<int> CountUnreadAsync(Guid userId, CancellationToken ct);
    Task<Notification?> FindForUserAsync(Guid id, Guid userId, CancellationToken ct);
    Task MarkReadAsync(Notification notification, CancellationToken ct);
    Task MarkAllReadAsync(Guid userId, CancellationToken ct);
    Task AddRangeAsync(IEnumerable<Notification> notifications, CancellationToken ct);
    Task<IReadOnlyList<Guid>> ListAdminUserIdsAsync(CancellationToken ct);
    Task<IReadOnlyList<Guid>> ListUserIdsByStudentIdsAsync(IReadOnlyCollection<Guid> studentIds, CancellationToken ct);
    Task<IReadOnlyList<Guid>> ListActivityParticipantUserIdsAsync(Guid activityId, CancellationToken ct);
    Task<Guid?> FindStudentUserIdByCodeAsync(string studentCode, CancellationToken ct);
    Task<Guid?> FindRegistrationStudentUserIdAsync(Guid registrationId, CancellationToken ct);
}

public sealed class NotificationService(INotificationRepository repository, TimeProvider clock)
{
    public async Task<NotificationPage> ListAsync(Guid userId, int page, CancellationToken ct)
    {
        var items = await repository.ListAsync(userId, page, ct);
        var unreadCount = await repository.CountUnreadAsync(userId, ct);
        return new NotificationPage(items.Items, items.PageNumber, items.HasMore, unreadCount);
    }

    public async Task<UnreadCountDto> UnreadCountAsync(Guid userId, CancellationToken ct) =>
        new(await repository.CountUnreadAsync(userId, ct));

    public async Task MarkReadAsync(Guid userId, Guid notificationId, CancellationToken ct)
    {
        var notification = await repository.FindForUserAsync(notificationId, userId, ct)
            ?? throw AppException.Missing("NOTIFICATION_NOT_FOUND", "Không tìm thấy thông báo.");
        if (notification.IsRead) return;
        notification.MarkAsRead();
        await repository.MarkReadAsync(notification, ct);
    }

    public Task MarkAllReadAsync(Guid userId, CancellationToken ct) =>
        repository.MarkAllReadAsync(userId, ct);

    public Task NotifyUserAsync(Guid userId, NotificationType type, string title, string message,
        string? referenceType, Guid? referenceId, CancellationToken ct) =>
        NotifyUsersAsync([userId], type, title, message, referenceType, referenceId, ct);

    public async Task NotifyStudentsAsync(IReadOnlyCollection<Guid> studentIds, NotificationType type,
        string title, string message, string? referenceType, Guid? referenceId, CancellationToken ct)
    {
        if (studentIds.Count == 0) return;
        var userIds = await repository.ListUserIdsByStudentIdsAsync(studentIds, ct);
        await NotifyUsersAsync(userIds, type, title, message, referenceType, referenceId, ct);
    }

    public async Task NotifyAdminsAsync(NotificationType type, string title, string message,
        string? referenceType, Guid? referenceId, CancellationToken ct)
    {
        var adminIds = await repository.ListAdminUserIdsAsync(ct);
        await NotifyUsersAsync(adminIds, type, title, message, referenceType, referenceId, ct);
    }

    public async Task NotifyOtherAdminsAsync(Guid actorId, NotificationType type, string title, string message,
        string? referenceType, Guid? referenceId, CancellationToken ct)
    {
        var adminIds = await repository.ListAdminUserIdsAsync(ct);
        await NotifyUsersAsync(adminIds.Where(x => x != actorId), type, title, message, referenceType, referenceId, ct);
    }

    public Task<IReadOnlyList<Guid>> ListActivityParticipantUserIdsAsync(Guid activityId, CancellationToken ct) =>
        repository.ListActivityParticipantUserIdsAsync(activityId, ct);

    public Task<Guid?> FindStudentUserIdByCodeAsync(string studentCode, CancellationToken ct) =>
        repository.FindStudentUserIdByCodeAsync(studentCode, ct);

    public Task<Guid?> FindRegistrationStudentUserIdAsync(Guid registrationId, CancellationToken ct) =>
        repository.FindRegistrationStudentUserIdAsync(registrationId, ct);

    public async Task NotifyUsersAsync(IEnumerable<Guid> userIds, NotificationType type, string title,
        string message, string? referenceType, Guid? referenceId, CancellationToken ct)
    {
        var distinctUsers = userIds.Where(id => id != Guid.Empty).Distinct().ToArray();
        if (distinctUsers.Length == 0) return;

        var now = clock.GetUtcNow();
        var items = distinctUsers.Select(userId => new Notification
        {
            UserId = userId,
            Type = type,
            Title = Truncate(title, 200),
            Message = Truncate(message, 1000),
            ReferenceType = referenceType,
            ReferenceId = referenceId,
            CreatedAt = now
        }).ToArray();

        await repository.AddRangeAsync(items, ct);
    }

    private static string Truncate(string value, int maxLength) =>
        value.Length <= maxLength ? value : value[..(maxLength - 1)] + "…";
}
