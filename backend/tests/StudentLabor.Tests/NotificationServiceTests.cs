using StudentLabor.Application;
using StudentLabor.Application.Features.Notifications;
using StudentLabor.Domain;
using Xunit;

namespace StudentLabor.Tests;

public sealed class NotificationServiceTests
{
    private sealed class FixedClock(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }

    private sealed class FakeNotificationRepository : INotificationRepository
    {
        public readonly List<Notification> Items = [];
        public readonly List<Guid> AdminIds = [];
        public readonly Dictionary<Guid, Guid> StudentUsers = [];
        public readonly Dictionary<string, Guid> CodeUsers = [];
        public readonly Dictionary<Guid, List<Guid>> ActivityUsers = [];
        public readonly Dictionary<Guid, Guid> RegistrationUsers = [];

        public Task<Page<NotificationDto>> ListAsync(Guid userId, int page, CancellationToken ct)
        {
            var rows = Items.Where(x => x.UserId == userId)
                .OrderByDescending(x => x.CreatedAt)
                .ThenBy(x => x.Id)
                .Skip(Page<NotificationDto>.Offset(page))
                .Take(Page<NotificationDto>.Size + 1)
                .Select(x => new NotificationDto(x.Id, x.Type, x.Title, x.Message, x.ReferenceType, x.ReferenceId, x.IsRead, x.CreatedAt))
                .ToList();
            return Task.FromResult(Page<NotificationDto>.From(rows, page));
        }

        public Task<int> CountUnreadAsync(Guid userId, CancellationToken ct) =>
            Task.FromResult(Items.Count(x => x.UserId == userId && !x.IsRead));

        public Task<Notification?> FindForUserAsync(Guid id, Guid userId, CancellationToken ct) =>
            Task.FromResult(Items.FirstOrDefault(x => x.Id == id && x.UserId == userId));

        public Task MarkReadAsync(Notification notification, CancellationToken ct) => Task.CompletedTask;

        public Task MarkAllReadAsync(Guid userId, CancellationToken ct)
        {
            foreach (var item in Items.Where(x => x.UserId == userId && !x.IsRead))
                item.MarkAsRead();
            return Task.CompletedTask;
        }

        public Task AddRangeAsync(IEnumerable<Notification> notifications, CancellationToken ct)
        {
            Items.AddRange(notifications);
            return Task.CompletedTask;
        }

        public Task<IReadOnlyList<Guid>> ListAdminUserIdsAsync(CancellationToken ct) =>
            Task.FromResult<IReadOnlyList<Guid>>(AdminIds);

        public Task<IReadOnlyList<Guid>> ListUserIdsByStudentIdsAsync(IReadOnlyCollection<Guid> studentIds, CancellationToken ct) =>
            Task.FromResult<IReadOnlyList<Guid>>(studentIds.Where(StudentUsers.ContainsKey).Select(id => StudentUsers[id]).Distinct().ToList());

        public Task<IReadOnlyList<Guid>> ListActivityParticipantUserIdsAsync(Guid activityId, CancellationToken ct) =>
            Task.FromResult<IReadOnlyList<Guid>>(ActivityUsers.TryGetValue(activityId, out var users) ? users : []);

        public Task<Guid?> FindStudentUserIdByCodeAsync(string studentCode, CancellationToken ct) =>
            Task.FromResult(CodeUsers.TryGetValue(studentCode, out var userId) ? (Guid?)userId : null);

        public Task<Guid?> FindRegistrationStudentUserIdAsync(Guid registrationId, CancellationToken ct) =>
            Task.FromResult(RegistrationUsers.TryGetValue(registrationId, out var userId) ? (Guid?)userId : null);
    }

    [Fact]
    public async Task NotifyUserAndMarkReadRespectsOwnership()
    {
        var repo = new FakeNotificationRepository();
        var clock = new FixedClock(new DateTimeOffset(2026, 12, 16, 7, 0, 0, TimeSpan.Zero));
        var service = new NotificationService(repo, clock);
        var owner = Guid.NewGuid();
        var other = Guid.NewGuid();
        var activityId = Guid.NewGuid();

        await service.NotifyUserAsync(owner, NotificationType.AssignedToActivity,
            "Được gán đợt", "Bạn vừa được gán vào đợt lao động.", "activity", activityId, CancellationToken.None);

        var page = await service.ListAsync(owner, 1, CancellationToken.None);
        Assert.Single(page.Items);
        Assert.Equal(1, page.UnreadCount);
        Assert.False(page.Items[0].IsRead);

        var otherUnread = await service.UnreadCountAsync(other, CancellationToken.None);
        Assert.Equal(0, otherUnread.UnreadCount);

        var ex = await Assert.ThrowsAsync<AppException>(() =>
            service.MarkReadAsync(other, page.Items[0].Id, CancellationToken.None));
        Assert.Equal("NOTIFICATION_NOT_FOUND", ex.Code);

        await service.MarkReadAsync(owner, page.Items[0].Id, CancellationToken.None);
        Assert.Equal(0, (await service.UnreadCountAsync(owner, CancellationToken.None)).UnreadCount);
    }

    [Fact]
    public async Task NotifyAdminsAndMarkAllReadUpdatesOnlyCaller()
    {
        var repo = new FakeNotificationRepository();
        var admin1 = Guid.NewGuid();
        var admin2 = Guid.NewGuid();
        repo.AdminIds.AddRange([admin1, admin2]);
        var service = new NotificationService(repo, new FixedClock(DateTimeOffset.UtcNow));

        await service.NotifyAdminsAsync(NotificationType.NewFeedbackReceived,
            "Góp ý mới", "Có góp ý mới.", "feedback", Guid.NewGuid(), CancellationToken.None);
        await service.NotifyAdminsAsync(NotificationType.PasswordResetRequested,
            "Khôi phục mật khẩu", "Có yêu cầu mới.", "password-reset", null, CancellationToken.None);

        Assert.Equal(2, (await service.UnreadCountAsync(admin1, CancellationToken.None)).UnreadCount);
        Assert.Equal(2, (await service.UnreadCountAsync(admin2, CancellationToken.None)).UnreadCount);

        await service.MarkAllReadAsync(admin1, CancellationToken.None);

        Assert.Equal(0, (await service.UnreadCountAsync(admin1, CancellationToken.None)).UnreadCount);
        Assert.Equal(2, (await service.UnreadCountAsync(admin2, CancellationToken.None)).UnreadCount);
    }
}
