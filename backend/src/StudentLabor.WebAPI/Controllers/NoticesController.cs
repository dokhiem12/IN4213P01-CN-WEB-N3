using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using StudentLabor.Application.Features.Notices;

namespace StudentLabor.WebAPI.Controllers;

// Anonymous on purpose: the public homepage shows general notices before anyone signs in.
[ApiController, AllowAnonymous, Route("api/notices")]
public sealed class NoticesController(NoticeService service) : ControllerBase
{
    [HttpGet]
    public Task<StudentLabor.Application.Page<NoticeDto>> List(int page = 1, CancellationToken ct = default) =>
        service.ListVisibleAsync(page, ct);
}

[Authorize(Roles = "Admin"), Route("api/admin/notices")]
public sealed class AdminNoticesController(NoticeService service) : AuthenticatedController
{
    [HttpGet]
    public Task<StudentLabor.Application.Page<AdminNoticeDto>> List(int page = 1, CancellationToken ct = default) =>
        service.ListAllAsync(page, ct);

    [HttpPost, Audit("Thông báo chung", "Đăng thông báo chung", "notice")]
    public Task<AdminNoticeDto> Create(NoticeInput input, CancellationToken ct) => service.CreateAsync(UserId, input, ct);

    [HttpPut("{id:guid}"), Audit("Thông báo chung", "Sửa thông báo chung", "notice")]
    public Task<AdminNoticeDto> Update(Guid id, NoticeInput input, CancellationToken ct) => service.UpdateAsync(id, input, ct);

    [HttpDelete("{id:guid}"), Audit("Thông báo chung", "Gỡ thông báo chung", "notice")]
    public async Task<IActionResult> Remove(Guid id, CancellationToken ct)
    {
        await service.RemoveAsync(id, ct);
        return NoContent();
    }
}
