using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using StudentLabor.Application.Features.Audit;
using StudentLabor.Application.Features.Corrections;
using StudentLabor.Domain;

namespace StudentLabor.WebAPI.Controllers;

// Read-only on purpose: audit entries cannot be edited or deleted through the API.
[Authorize(Roles = "Admin"), Route("api/admin/audit-logs")]
public sealed class AuditLogsController(AuditService service) : AuthenticatedController
{
    [HttpGet]
    public Task<StudentLabor.Application.Page<AuditRow>> List([FromQuery] AuditFilter filter, CancellationToken ct) =>
        service.ListAsync(filter, ct);

    [HttpGet("actors")]
    public Task<IReadOnlyList<AuditActor>> Actors(CancellationToken ct) => service.ActorsAsync(ct);
}

[Authorize(Roles = "Admin"), Route("api/admin/corrections")]
public sealed class CorrectionsController(CorrectionService service) : AuthenticatedController
{
    [HttpGet]
    public Task<StudentLabor.Application.Page<CorrectionDto>> List(CorrectionStatus? status, Guid? activityId,
        int page = 1, CancellationToken ct = default) => service.ListAsync(status, activityId, page, ct);

    [HttpPost("/api/admin/activities/{activityId:guid}/registrations/{registrationId:guid}/corrections")]
    [Audit("Kết quả", "Lập phiếu điều chỉnh", "registration")]
    public Task<CorrectionDto> Create(Guid activityId, Guid registrationId, CorrectionInput input, CancellationToken ct) =>
        service.CreateAsync(UserId, activityId, registrationId, input, ct);

    [HttpPost("{id:guid}/approve"), Audit("Kết quả", "Duyệt phiếu điều chỉnh", "correction")]
    public Task<CorrectionDto> Approve(Guid id, CancellationToken ct) => service.ApproveAsync(UserId, id, ct);

    [HttpPost("{id:guid}/reject"), Audit("Kết quả", "Từ chối phiếu điều chỉnh", "correction")]
    public Task<CorrectionDto> Reject(Guid id, CorrectionDecisionInput input, CancellationToken ct) =>
        service.RejectAsync(UserId, id, input, ct);

    [HttpPost("{id:guid}/cancel"), Audit("Kết quả", "Hủy phiếu điều chỉnh", "correction")]
    public Task<CorrectionDto> Cancel(Guid id, CancellationToken ct) => service.CancelAsync(UserId, id, ct);
}
