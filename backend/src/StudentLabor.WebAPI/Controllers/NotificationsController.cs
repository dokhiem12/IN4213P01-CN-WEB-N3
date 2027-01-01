using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using StudentLabor.Application.Features.Notifications;

namespace StudentLabor.WebAPI.Controllers;

[Authorize, Route("api/notifications")]
public sealed class NotificationsController(NotificationService service) : AuthenticatedController
{
    [HttpGet]
    public Task<NotificationPage> List(int page = 1, CancellationToken ct = default) =>
        service.ListAsync(UserId, page, ct);

    [HttpGet("unread-count"), SkipSessionRenewal]
    public Task<UnreadCountDto> UnreadCount(CancellationToken ct) =>
        service.UnreadCountAsync(UserId, ct);

    [HttpPost("{id:guid}/read")]
    public async Task<IActionResult> MarkRead(Guid id, CancellationToken ct)
    {
        await service.MarkReadAsync(UserId, id, ct);
        return NoContent();
    }

    [HttpPost("read-all")]
    public async Task<IActionResult> MarkAllRead(CancellationToken ct)
    {
        await service.MarkAllReadAsync(UserId, ct);
        return NoContent();
    }
}
