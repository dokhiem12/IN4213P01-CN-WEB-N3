using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.Options;
using StudentLabor.Application;
using StudentLabor.Application.Features.Identity;
using StudentLabor.Application.Features.Activities;
using StudentLabor.Application.Features.Completion;
using StudentLabor.Application.Features.Feedback;
using StudentLabor.Application.Features.Registrations;
using StudentLabor.Application.Features.AI;
using StudentLabor.Application.Features.Recommendations;
using StudentLabor.Domain;
namespace StudentLabor.WebAPI.Controllers;

[ApiController]
public abstract class AuthenticatedController : ControllerBase
{
    protected Guid UserId => Guid.Parse(User.FindFirstValue("sub")!);
}

[Route("api/auth")]
public sealed class AuthController(IdentityService service) : AuthenticatedController
{
    [HttpPost("forgot-password"), EnableRateLimiting("recovery")]
    public async Task<IActionResult> ForgotPassword(ForgotPasswordInput input, [FromServices] PasswordResetService resets, CancellationToken ct)
    {
        await resets.RequestAsync(input, ct);
        return Accepted();
    }
    [HttpPost("reset-password"), EnableRateLimiting("reset")]
    public async Task<IActionResult> ResetPassword(ResetPasswordInput input, [FromServices] PasswordResetService resets, CancellationToken ct)
    {
        await resets.ResetAsync(input, ct);
        return NoContent();
    }
    [HttpPost("login"), EnableRateLimiting("login")]
    public async Task<LoginDto> Login(LoginInput input, CancellationToken ct)
    {
        var session = await service.LoginAsync(input, ct);
        SessionCookies.Issue(HttpContext, session);
        return session;
    }
    [HttpPost("change-password"), Authorize, EnableRateLimiting("change-password")]
    public async Task<LoginDto> ChangePassword(ChangePasswordInput input, CancellationToken ct)
    {
        var session = await service.ChangePasswordAsync(UserId, input, ct);
        SessionCookies.Issue(HttpContext, session);
        return session;
    }
    [HttpGet("me"), Authorize]
    public async Task<AccountDto> Me(CancellationToken ct)
    {
        var account = await service.MeAsync(UserId, ct);
        SessionCookies.EnsureCsrf(HttpContext);
        return account;
    }
    [HttpPost("logout"), Authorize]
    public IActionResult Logout()
    {
        SessionCookies.Clear(HttpContext);
        return NoContent();
    }
}

public static class SessionCookies
{
    public const string SessionCookieName = "sl_session";
    public const string CsrfCookieName = "sl_csrf";
    public const string CsrfHeaderName = "X-CSRF-Token";

    public static void Issue(HttpContext context, LoginDto session)
    {
        var isHttps = context.Request.IsHttps;
        context.Response.Cookies.Append(SessionCookieName, session.AccessToken, new CookieOptions
        {
            HttpOnly = true,
            Secure = isHttps,
            SameSite = SameSiteMode.Lax,
            Expires = session.ExpiresAt,
            Path = "/",
            IsEssential = true
        });
        WriteCsrfCookie(context, session.ExpiresAt);
    }

    public static void EnsureCsrf(HttpContext context)
    {
        if (!context.Request.Headers.ContainsKey("Authorization") &&
            context.Request.Cookies.ContainsKey(SessionCookieName))
        {
            if (context.Request.Cookies.TryGetValue(CsrfCookieName, out var existing) && !string.IsNullOrWhiteSpace(existing))
                context.Response.Headers[CsrfHeaderName] = existing;
            else
                WriteCsrfCookie(context, DateTimeOffset.UtcNow.AddHours(1));
        }
    }

    public static void Clear(HttpContext context)
    {
        var isHttps = context.Request.IsHttps;
        var options = new CookieOptions { Path = "/", Secure = isHttps, SameSite = SameSiteMode.Lax };
        context.Response.Cookies.Delete(SessionCookieName, options);
        context.Response.Cookies.Delete(CsrfCookieName, options);
    }

    public static bool RequiresCsrfCheck(HttpRequest request) =>
        (HttpMethods.IsPost(request.Method) || HttpMethods.IsPut(request.Method) ||
         HttpMethods.IsPatch(request.Method) || HttpMethods.IsDelete(request.Method)) &&
        !request.Headers.ContainsKey("Authorization") &&
        request.Cookies.ContainsKey(SessionCookieName);

    public static bool HasValidCsrf(HttpRequest request)
    {
        if (!request.Cookies.TryGetValue(CsrfCookieName, out var cookie) || string.IsNullOrWhiteSpace(cookie))
            return false;
        if (!request.Headers.TryGetValue(CsrfHeaderName, out var headerValues))
            return false;
        var header = headerValues.ToString();
        if (string.IsNullOrWhiteSpace(header)) return false;
        var cookieBytes = Encoding.UTF8.GetBytes(cookie);
        var headerBytes = Encoding.UTF8.GetBytes(header);
        return cookieBytes.Length == headerBytes.Length &&
               CryptographicOperations.FixedTimeEquals(cookieBytes, headerBytes);
    }

    private static void WriteCsrfCookie(HttpContext context, DateTimeOffset expiresAt)
    {
        var csrf = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32))
            .TrimEnd('=').Replace('+', '-').Replace('/', '_');
        context.Response.Cookies.Append(CsrfCookieName, csrf, new CookieOptions
        {
            HttpOnly = false,
            Secure = context.Request.IsHttps,
            SameSite = SameSiteMode.Lax,
            Expires = expiresAt,
            Path = "/",
            IsEssential = true
        });
        context.Response.Headers[CsrfHeaderName] = csrf;
    }
}
[Authorize(Roles = "Admin"), Route("api/admin/password-resets")]
public sealed class PasswordResetsController(PasswordResetService service) : AuthenticatedController
{
    [HttpGet]
    public Task<StudentLabor.Application.Page<PasswordResetRow>> List(int page = 1, CancellationToken ct = default) =>
        service.ListAsync(page, ct);

    [HttpPost("{id:guid}/issue")]
    public Task<IssuedCode> Issue(Guid id, CancellationToken ct) => service.IssueAsync(UserId, id, ct);

    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> Cancel(Guid id, CancellationToken ct)
    {
        await service.CancelAsync(id, ct);
        return NoContent();
    }
}

[Authorize(Roles = "Admin"), Route("api/admin/students")]
public sealed class StudentsAdminController(IdentityService service, RegistrationService registrations) : AuthenticatedController
{
    [HttpGet]
    public Task<StudentLabor.Application.Page<StudentDto>> List(string? search, int page = 1, CancellationToken ct = default) =>
        service.ListAsync(search, page, ct);
    [HttpGet("{id:guid}")] public Task<StudentDto> Get(Guid id, CancellationToken ct) => service.FindAsync(id, ct);
    [HttpGet("{id:guid}/registrations")]
    public Task<AdminStudentHistory> Registrations(Guid id, RegistrationStatus? status,
        int page = 1, bool reviewedOnly = false, CancellationToken ct = default) =>
        registrations.AdminHistoryAsync(id, status, page, ct, reviewedOnly);
    [HttpPost] public Task<StudentDto> Create(StudentInput input, CancellationToken ct) => service.CreateAsync(input, ct);
    [HttpPut("{id:guid}")] public Task<StudentDto> Update(Guid id, StudentUpdate input, CancellationToken ct) => service.UpdateAsync(id, input, ct);
    [HttpGet("{id:guid}/completion")]
    public Task<LaborProgress> Completion(Guid id, [FromServices] CompletionService completion, CancellationToken ct) =>
        completion.ForStudentAsync(id, ct);
    [HttpPut("{id:guid}/labor-reduction")]
    public Task<LaborProgress> SetReduction(Guid id, ReductionInput input, [FromServices] CompletionService completion,
        CancellationToken ct) => completion.SetReductionAsync(UserId, id, input, ct);
    [HttpDelete("{id:guid}/labor-reduction")]
    public Task<LaborProgress> RemoveReduction(Guid id, [FromServices] CompletionService completion, CancellationToken ct) =>
        completion.RemoveReductionAsync(UserId, id, ct);
    [HttpGet("{id:guid}/labor-reduction/history")]
    public Task<IReadOnlyList<ReductionDecisionDto>> ReductionHistory(Guid id, [FromServices] CompletionService completion,
        CancellationToken ct) => completion.ReductionHistoryAsync(id, ct);
    [HttpPost("{id:guid}/certificate")]
    public Task<CertificateDto> IssueCertificate(Guid id, [FromServices] CompletionService completion, CancellationToken ct) =>
        completion.IssueCertificateAsync(UserId, id, ct);
}
[Authorize(Roles = "Admin"), Route("api/admin/certificates")]
public sealed class CertificatesAdminController(CompletionService service) : AuthenticatedController
{
    [HttpGet]
    public Task<StudentLabor.Application.Page<CompletionRow>> List(CompletionFilter filter = CompletionFilter.AwaitingCertificate,
        int page = 1, CancellationToken ct = default) => service.ListAsync(filter, page, ct);
    [HttpGet("{id:guid}")]
    public Task<CertificatePrintDto> Get(Guid id, CancellationToken ct) => service.GetCertificateForPrintAsync(id, ct);
    [HttpPost("{id:guid}/collect")]
    public Task<CertificateDto> Collect(Guid id, CancellationToken ct) => service.CollectCertificateAsync(UserId, id, ct);
    [HttpPost("{id:guid}/revoke")]
    public Task<CertificateDto> Revoke(Guid id, RevokeCertificateInput input, CancellationToken ct) =>
        service.RevokeCertificateAsync(UserId, id, input, ct);
}
[Authorize(Roles = "Student"), Route("api/students/me")]
public sealed class StudentController(IdentityService identity, RegistrationService registrations) : AuthenticatedController
{
    [HttpGet] public Task<StudentDto> Profile(CancellationToken ct) => identity.MyProfileAsync(UserId, ct);
    [HttpGet("registrations")]
    public Task<StudentLabor.Application.Page<HistoryItem>> History(RegistrationStatus? status,
        int page = 1, DateOnly? from = null, DateOnly? to = null, CancellationToken ct = default) =>
        registrations.MyHistoryAsync(UserId, status, page, from, to, ct);
    [HttpGet("labor-results")] public Task<ResultsDto> Results(int page = 1, CancellationToken ct = default) => registrations.MyResultsAsync(UserId, page, ct);
    [HttpGet("dashboard")] public Task<StudentDashboard> Dashboard(CancellationToken ct) => registrations.StudentDashboardAsync(UserId, ct);
    [HttpGet("completion")] public Task<LaborProgress> Completion(CancellationToken ct) => registrations.MyProgressAsync(UserId, ct);
}
[Authorize(Roles = "Admin"), Route("api/admin/activities")]
public sealed class ActivitiesAdminController(ActivityService service, RegistrationService registrations,
    ParticipationService participation, QrAttendanceService qrAttendance) : AuthenticatedController
{
    [HttpGet]
    public Task<StudentLabor.Application.Page<ActivityDto>> List([FromQuery] ActivityFilter filter, CancellationToken ct) =>
        service.ListAsync(filter, false, false, ct);
    [HttpGet("{id:guid}")] public Task<ActivityDto> Get(Guid id, CancellationToken ct) => service.GetAsync(id, false, ct);
    [HttpPost] public Task<ActivityDto> Create(ActivityInput input, CancellationToken ct) => service.CreateAsync(UserId, input, ct);
    [HttpPut("{id:guid}")] public Task<ActivityDto> Update(Guid id, ActivityInput input, CancellationToken ct) => service.UpdateAsync(id, input, ct);
    [HttpPut("{id:guid}/session-credit")]
    public Task<ActivityDto> ConfigureLegacySessions(Guid id, LegacySessionCreditInput input, CancellationToken ct) =>
        service.ConfigureLegacySessionsAsync(id, input, ct);
    [HttpPost("{id:guid}/open")] public Task<ActivityDto> Open(Guid id, CancellationToken ct) => service.TransitionAsync(id, ActivityStatus.Open, ct);
    [HttpPost("{id:guid}/close")] public Task<ActivityDto> Close(Guid id, CancellationToken ct) => service.TransitionAsync(id, ActivityStatus.Closed, ct);
    [HttpPost("{id:guid}/complete")] public Task<ActivityDto> Complete(Guid id, CancellationToken ct) => service.TransitionAsync(id, ActivityStatus.Completed, ct);
    [HttpPost("{id:guid}/cancel")] public Task<ActivityDto> Cancel(Guid id, CancelActivityInput input, CancellationToken ct) =>
        service.CancelAsync(UserId, id, input, ct);
    [HttpGet("{id:guid}/registrations")]
    public Task<StudentLabor.Application.Page<ActivityRegistration>> Registrations(Guid id, int page = 1, bool late = false,
        CancellationToken ct = default) => registrations.ForActivityAsync(id, page, ct, late);
    [HttpPost("{id:guid}/registrations/{registrationId:guid}/review")]
    public async Task<IActionResult> Review(Guid id, Guid registrationId, ReviewInput input,
        [FromServices] FeedbackService feedback, CancellationToken ct)
    {
        await feedback.ReviewAsync(UserId, id, registrationId, input, ct);
        return NoContent();
    }
    [HttpPost("{id:guid}/registrations/assign")]
    public Task<IReadOnlyList<AssignmentOutcome>> Assign(Guid id, AssignRegistrationsInput input, CancellationToken ct) =>
        registrations.AssignAsync(UserId, id, input, ct);
    [HttpPut("{id:guid}/registrations/{registrationId:guid}/attendance")]
    public Task<AttendanceDto> Mark(Guid id, Guid registrationId, AttendanceInput input, CancellationToken ct) =>
        participation.MarkAsync(UserId, id, registrationId, input.Status, ct);
    [HttpPost("{id:guid}/registrations/{registrationId:guid}/remove")]
    public Task<RegistrationDto> Remove(Guid id, Guid registrationId, RemoveRegistrationInput input, CancellationToken ct) =>
        registrations.RemoveAsync(UserId, id, registrationId, input, ct);
    [HttpPost("{id:guid}/registrations/{registrationId:guid}/attendance/reset")]
    public Task<AttendanceDto?> ResetAttendance(Guid id, Guid registrationId,
        [FromBody(EmptyBodyBehavior = EmptyBodyBehavior.Allow)] AttendanceResetInput? input, CancellationToken ct) =>
        participation.ResetAsync(UserId, id, registrationId, input ?? new(null), ct);
    [HttpPost("{id:guid}/registrations/{registrationId:guid}/restore")]
    public Task<RegistrationDto> Restore(Guid id, Guid registrationId, CancellationToken ct) =>
        registrations.RestoreAsync(UserId, id, registrationId, ct);
    [HttpPost("{id:guid}/weather")]
    public Task<WeatherDto> RecordWeather(Guid id, WeatherInput input, CancellationToken ct) =>
        participation.RecordWeatherAsync(UserId, id, input, ct);
    [HttpDelete("{id:guid}/weather")]
    public Task<WeatherUndoDto> UndoWeather(Guid id, CancellationToken ct) => participation.UndoWeatherAsync(id, ct);
    [HttpPut("{id:guid}/registrations/{registrationId:guid}/area-leader")]
    public Task<AreaLeaderDto> SetAreaLeader(Guid id, Guid registrationId, AreaLeaderInput input, CancellationToken ct) =>
        participation.SetAreaLeaderAsync(id, registrationId, input, ct);
    [HttpPut("{id:guid}/registrations/work-area")]
    public Task<WorkAreaDto> AssignWorkArea(Guid id, WorkAreaInput input, CancellationToken ct) =>
        participation.AssignWorkAreaAsync(id, input, ct);
    [HttpPost("{id:guid}/work-areas/inspect")]
    public Task<InspectionDto> InspectWorkArea(Guid id, InspectWorkAreaInput input, CancellationToken ct) =>
        participation.InspectWorkAreaAsync(UserId, id, input, ct);
    [HttpPost("{id:guid}/results/confirm-present")]
    public Task<BulkConfirmDto> ConfirmPresent(Guid id, CancellationToken ct) =>
        participation.ConfirmPresentAsync(UserId, id, ct);
    [HttpPost("{id:guid}/attendance/mark-unrecorded-absent")]
    public Task<BulkAbsenceDto> MarkUnrecordedAbsent(Guid id, CancellationToken ct) =>
        participation.MarkUnrecordedAbsentAsync(UserId, id, ct);
    [HttpPut("{id:guid}/registrations/{registrationId:guid}/attendance/visit")]
    public Task<AttendanceDto> RecordVisit(Guid id, Guid registrationId, AttendanceVisitInput input, CancellationToken ct) =>
        participation.RecordVisitAsync(UserId, id, registrationId, input, ct);
    [HttpPost("{id:guid}/registrations/{registrationId:guid}/confirm")]
    public Task<ResultDto> Confirm(Guid id, Guid registrationId,
        [FromBody(EmptyBodyBehavior = EmptyBodyBehavior.Allow)] LaborResultInput? input, CancellationToken ct) =>
        participation.ConfirmAsync(UserId, id, registrationId, ct, input);
    [HttpPost("{id:guid}/qr-token")]
    public Task<QrTokenDto> IssueQrToken(Guid id, IssueQrTokenInput input, CancellationToken ct) =>
        qrAttendance.IssueQrTokenAsync(id, UserId, input.Mode, ct);
}
public sealed record AttendanceInput(AttendanceStatus Status);

[Authorize(Roles = "Student"), Route("api/activities")]
public sealed class ActivitiesController(RegistrationService registrations,
    QrAttendanceService qrAttendance) : AuthenticatedController
{
    [HttpGet]
    public Task<StudentLabor.Application.Page<ActivityDto>> List([FromQuery] ActivityFilter filter, CancellationToken ct) =>
        registrations.ListForStudentAsync(UserId, filter, ct);
    [HttpGet("{id:guid}")] public Task<ActivityDto> Get(Guid id, CancellationToken ct) => registrations.GetDetailsAsync(UserId, id, ct);
    [HttpPost("{id:guid}/registrations")] public Task<RegistrationDto> Register(Guid id, CancellationToken ct) => registrations.RegisterAsync(UserId, id, ct);
    [HttpPost("{id:guid}/registrations/{registrationId:guid}/cancel")]
    public Task<RegistrationDto> Cancel(Guid id, Guid registrationId, CancellationToken ct) =>
        registrations.CancelAsync(UserId, id, registrationId, ct);
    [HttpPost("qr-check-in"), EnableRateLimiting("qr-check-in")]
    public Task<QrCheckInResultDto> QrCheckIn(QrCheckInInput input, CancellationToken ct) =>
        qrAttendance.RedeemQrTokenAsync(input, UserId, ct);
}
[Authorize(Roles = "Admin"), Route("api/admin/dashboard")]
public sealed class DashboardController(RegistrationService service) : ControllerBase
{
    [HttpGet] public Task<AdminDashboard> Get(CancellationToken ct) => service.AdminDashboardAsync(ct);
}
[Authorize(Roles = "Student"), Route("api/ai")]
public sealed class AiController(ChatService chat, AiActions actions, AiSettings settings) : AuthenticatedController
{
    [HttpGet("status")] public object Status() => new { configured = settings.Configured };
    [HttpGet("conversations")] public Task<StudentLabor.Application.Page<ConversationDto>> List(int page = 1, CancellationToken ct = default) => chat.ListAsync(UserId, page, ct);
    [HttpPost("conversations")] public Task<ConversationDto> Create(CancellationToken ct) => chat.CreateAsync(UserId, ct);
    [HttpGet("conversations/{id:guid}/messages")]
    public Task<StudentLabor.Application.Page<ChatDto>> History(Guid id, int page = 1, CancellationToken ct = default) =>
        chat.HistoryAsync(UserId, id, page, ct);
    [HttpPost("conversations/{id:guid}/messages"), EnableRateLimiting("chat")]
    public Task<ChatDto> Send(Guid id, ChatInput input, CancellationToken ct) => chat.SendAsync(UserId, id, input, ct);

    [HttpPost("conversations/{id:guid}/messages/stream"), EnableRateLimiting("chat")]
    public async Task Stream(Guid id, ChatInput input, [FromServices] IOptions<JsonOptions> json,
        [FromServices] ILogger<AiController> logger, CancellationToken ct)
    {
        try
        {
            var turn = await chat.SendAsync(UserId, id, input, ct,
                token => WriteEventAsync("processing", new { }, token));

            // Application has validated citations, moderated the answer, and persisted the final turn.
            if (turn.Answer is { Length: > 0 } answer)
            {
                var first = true;
                foreach (var words in answer.Split(' ').Chunk(6))
                {
                    await WriteEventAsync("answer", new { text = (first ? "" : " ") + string.Join(' ', words) }, ct);
                    first = false;
                }
            }
            await WriteEventAsync("complete", turn, ct);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested) { }
        catch (AppException error) when (Response.HasStarted)
        {
            await WriteEventAsync("error", new { error.Code, error.Message, error.Status, error.FieldErrors }, ct);
        }
        catch (Exception error) when (Response.HasStarted && !ct.IsCancellationRequested)
        {
            logger.LogError("AI stream failed {TraceId} {ErrorType}", HttpContext.TraceIdentifier, error.GetType().Name);
            await WriteEventAsync("error",
                new { code = "INTERNAL_ERROR", message = "Luồng phản hồi gặp lỗi. Vui lòng thử lại.", status = 500 }, ct);
        }

        async Task WriteEventAsync(string name, object data, CancellationToken token)
        {
            if (!Response.HasStarted)
            {
                Response.ContentType = "text/event-stream; charset=utf-8";
                Response.Headers["X-Accel-Buffering"] = "no";
            }
            var body = JsonSerializer.Serialize(data, json.Value.JsonSerializerOptions);
            await Response.WriteAsync($"event: {name}\ndata: {body}\n\n", token);
            await Response.Body.FlushAsync(token);
        }
    }

    [HttpPost("actions/{id:guid}/confirm")] public Task<RegistrationDto> Confirm(Guid id, CancellationToken ct) => actions.ConfirmAsync(UserId, id, ct);
    [HttpPost("actions/{id:guid}/decline")] public Task<PendingDto> Decline(Guid id, CancellationToken ct) => actions.DeclineAsync(UserId, id, ct);
}

[Authorize(Roles = "Student"), Route("api/ai/recommendations")]
public sealed class RecommendationsController(RecommendationService service) : AuthenticatedController
{
    [HttpPost, EnableRateLimiting("chat")]
    public Task<RecommendationResult> Recommend(RecommendationInput input, CancellationToken ct) =>
        service.RecommendAsync(UserId, input, ct);
}

[ApiController, Authorize(Roles = "Admin"), Route("api/admin/ai/usage")]
public sealed class AiUsageController(AiUsageReportService service) : ControllerBase
{
    [HttpGet]
    public Task<AiUsageReport> Get(DateOnly? from, DateOnly? to, CancellationToken ct) => service.GetAsync(from, to, ct);
}
