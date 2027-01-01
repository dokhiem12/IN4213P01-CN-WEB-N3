using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using StudentLabor.Application.Features.Announcements;

namespace StudentLabor.WebAPI.Controllers;

[Authorize(Roles = "Admin"), Route("api/admin/activities/{id:guid}/announcements")]
public sealed class AnnouncementsController(AnnouncementService service) : AuthenticatedController
{
    [HttpGet]
    public Task<AnnouncementOverview> Overview(Guid id, CancellationToken ct) => service.OverviewAsync(id, ct);

    [HttpPost("preview")]
    public Task<AnnouncementPreview> Preview(Guid id, AnnouncementInput input, CancellationToken ct) =>
        service.PreviewAsync(id, input, ct);

    [HttpPost, Audit("Đợt lao động", "Gửi thông báo", "activity")]
    public Task<AnnouncementDto> Send(Guid id, AnnouncementInput input, CancellationToken ct) =>
        service.SendAsync(UserId, id, input, ct);
}
