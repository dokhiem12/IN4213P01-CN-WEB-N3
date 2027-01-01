using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using StudentLabor.Application.Features.Activities;
using StudentLabor.Application.Features.ClassRequests;
using StudentLabor.Application.Features.Identity;
using StudentLabor.Domain;
using Page = StudentLabor.Application.Page<StudentLabor.Application.Features.ClassRequests.ClassRequestSummary>;

using StudentLabor.WebAPI;
namespace StudentLabor.WebAPI.Controllers;

/// <summary>Class representative side. The role is read from the database on each call, never from the token.</summary>
[Authorize(Roles = "Student"), Route("api/class-requests")]
public sealed class ClassRequestsController(ClassRequestService service) : AuthenticatedController
{
    [HttpGet("status")]
    public Task<RepresentativeStatus> Status(CancellationToken ct) => service.StatusAsync(UserId, ct);

    [HttpGet("classmates")]
    public Task<StudentLabor.Application.Page<ClassmateDto>> Classmates(string? search, int page = 1,
        CancellationToken ct = default) => service.ClassmatesAsync(UserId, search, page, ct);

    [HttpGet]
    public Task<Page> Mine(ClassRequestStatus? status, int page = 1, CancellationToken ct = default) =>
        service.MineAsync(UserId, status, page, ct);

    [HttpGet("{id:guid}")]
    public Task<ClassRequestDetail> Get(Guid id, CancellationToken ct) => service.GetMineAsync(UserId, id, ct);

    [HttpPost]
    public Task<ClassRequestDetail> Create(ClassRequestInput input, CancellationToken ct) =>
        service.CreateAsync(UserId, input, ct);

    [HttpPut("{id:guid}")]
    public Task<ClassRequestDetail> Update(Guid id, ClassRequestInput input, CancellationToken ct) =>
        service.UpdateAsync(UserId, id, input, ct);

    [HttpPost("{id:guid}/submit")]
    public Task<ClassRequestDetail> Submit(Guid id, CancellationToken ct) => service.SubmitAsync(UserId, id, ct);
}

[Authorize(Roles = "Admin"), Route("api/admin/class-requests")]
public sealed class ClassRequestsAdminController(ClassRequestService service) : AuthenticatedController
{
    [HttpGet]
    public Task<Page> List(ClassRequestStatus? status, int page = 1, CancellationToken ct = default) =>
        service.ListAsync(status, page, ct);

    [HttpGet("{id:guid}")]
    public Task<ClassRequestDetail> Get(Guid id, CancellationToken ct) => service.GetAsync(id, ct);

    [HttpPost("{id:guid}/approve")]
    [Audit("Đăng ký", "Duyệt yêu cầu theo lớp", "class-request")]
    public Task<ClassRequestApproval> Approve(Guid id, ClassRequestApprovalInput input, CancellationToken ct) =>
        service.ApproveAsync(UserId, id, input, ct);

    [HttpPost("{id:guid}/request-revision")]
    [Audit("Đăng ký", "Trả lại yêu cầu theo lớp", "class-request")]
    public Task<ClassRequestDetail> RequestRevision(Guid id, ClassRequestDecisionInput input, CancellationToken ct) =>
        service.RequestRevisionAsync(UserId, id, input, ct);

    [HttpPost("{id:guid}/reject")]
    [Audit("Đăng ký", "Từ chối yêu cầu theo lớp", "class-request")]
    public Task<ClassRequestDetail> Reject(Guid id, ClassRequestDecisionInput input, CancellationToken ct) =>
        service.RejectAsync(UserId, id, input, ct);
}

[Authorize(Roles = "Admin"), Route("api/admin/students")]
public sealed class ClassRepresentativesAdminController(ClassRequestService service) : AuthenticatedController
{
    [HttpPut("{id:guid}/class-representative")]
    [Audit("Sinh viên", "Cấp/thu quyền lớp phó", "student")]
    public Task<StudentDto> Set(Guid id, RepresentativeInput input, CancellationToken ct) =>
        service.SetRepresentativeAsync(id, input, ct);
}
