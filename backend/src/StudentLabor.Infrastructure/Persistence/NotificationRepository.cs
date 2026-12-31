using Microsoft.EntityFrameworkCore;
using StudentLabor.Application;
using StudentLabor.Application.Features.Notifications;
using StudentLabor.Domain;

namespace StudentLabor.Infrastructure.Persistence;

public sealed class NotificationRepository(LaborDbContext db) : INotificationRepository
{
    public async Task<Page<NotificationDto>> ListAsync(Guid userId, int page, CancellationToken ct)
    {
        var rows = await db.Notifications.AsNoTracking()
            .Where(x => x.UserId == userId)
            .OrderByDescending(x => x.CreatedAt)
            .ThenBy(x => x.Id)
            .Skip(Page<NotificationDto>.Offset(page))
            .Take(Page<NotificationDto>.Size + 1)
            .Select(x => new NotificationDto(
                x.Id, x.Type, x.Title, x.Message, x.ReferenceType, x.ReferenceId, x.IsRead, x.CreatedAt))
            .ToListAsync(ct);
        return Page<NotificationDto>.From(rows, page);
    }

    public Task<int> CountUnreadAsync(Guid userId, CancellationToken ct) =>
        db.Notifications.AsNoTracking().CountAsync(x => x.UserId == userId && !x.IsRead, ct);

    public Task<Notification?> FindForUserAsync(Guid id, Guid userId, CancellationToken ct) =>
        db.Notifications.FirstOrDefaultAsync(x => x.Id == id && x.UserId == userId, ct);

    public Task MarkReadAsync(Notification notification, CancellationToken ct) =>
        db.SaveChangesAsync(ct);

    public Task MarkAllReadAsync(Guid userId, CancellationToken ct) =>
        db.Notifications
            .Where(x => x.UserId == userId && !x.IsRead)
            .ExecuteUpdateAsync(setters => setters.SetProperty(x => x.IsRead, true), ct);

    public async Task AddRangeAsync(IEnumerable<Notification> notifications, CancellationToken ct)
    {
        await db.Notifications.AddRangeAsync(notifications, ct);
        await db.SaveChangesAsync(ct);
    }

    public async Task<IReadOnlyList<Guid>> ListAdminUserIdsAsync(CancellationToken ct) =>
        await db.Users.AsNoTracking()
            .Where(x => x.Role == UserRole.Admin)
            .Select(x => x.Id)
            .ToListAsync(ct);

    public async Task<IReadOnlyList<Guid>> ListUserIdsByStudentIdsAsync(IReadOnlyCollection<Guid> studentIds, CancellationToken ct) =>
        await db.Students.AsNoTracking()
            .Where(x => studentIds.Contains(x.Id))
            .Select(x => x.UserId)
            .Distinct()
            .ToListAsync(ct);

    public async Task<IReadOnlyList<Guid>> ListActivityParticipantUserIdsAsync(Guid activityId, CancellationToken ct) =>
        await (from registration in db.Registrations.AsNoTracking()
               join student in db.Students.AsNoTracking() on registration.StudentId equals student.Id
               where registration.ActivityId == activityId && registration.Status != RegistrationStatus.Cancelled
               select student.UserId)
            .Distinct()
            .ToListAsync(ct);

    public async Task<Guid?> FindStudentUserIdByCodeAsync(string studentCode, CancellationToken ct) =>
        await db.Students.AsNoTracking()
            .Where(x => x.StudentCode == studentCode)
            .Select(x => (Guid?)x.UserId)
            .FirstOrDefaultAsync(ct);

    public async Task<Guid?> FindRegistrationStudentUserIdAsync(Guid registrationId, CancellationToken ct) =>
        await (from registration in db.Registrations.AsNoTracking()
               join student in db.Students.AsNoTracking() on registration.StudentId equals student.Id
               where registration.Id == registrationId
               select (Guid?)student.UserId)
            .FirstOrDefaultAsync(ct);
}
