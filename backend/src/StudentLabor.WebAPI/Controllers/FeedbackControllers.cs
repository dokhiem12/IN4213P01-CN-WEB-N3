using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using StudentLabor.Application.Features.Feedback;

namespace StudentLabor.WebAPI.Controllers;

[Authorize(Roles = "Student"), Route("api/students/me/feedback")]
public sealed class StudentFeedbackController(FeedbackService service) : AuthenticatedController
{
    [HttpGet]
    public Task<StudentLabor.Application.Page<FeedbackItem>> Mine(bool? replied, int page = 1, CancellationToken ct = default) =>
        service.MineAsync(UserId, replied, page, ct);

    [HttpPost]
    public async Task<ActionResult<FeedbackItem>> Submit(FeedbackInput input, CancellationToken ct)
    {
        var created = await service.SubmitAsync(UserId, input, ct);
        return StatusCode(StatusCodes.Status201Created, created);
    }
}

[Authorize(Roles = "Admin"), Route("api/admin/feedback")]
public sealed class AdminFeedbackController(FeedbackService service) : AuthenticatedController
{
    [HttpGet]
    public Task<StudentLabor.Application.Page<FeedbackItem>> Inbox(bool? replied, int page = 1, CancellationToken ct = default) =>
        service.InboxAsync(replied, page, ct);

    [HttpPost("{id:guid}/reply")]
    public async Task<IActionResult> Reply(Guid id, ReplyInput input, CancellationToken ct)
    {
        await service.ReplyAsync(UserId, id, input, ct);
        return NoContent();
    }
}
