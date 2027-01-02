using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using StudentLabor.Application;
using StudentLabor.Application.Features.Identity;
using StudentLabor.Application.Features.Activities;
using StudentLabor.Application.Features.Catalog;
using StudentLabor.Application.Features.Completion;
using StudentLabor.Application.Features.Feedback;
using StudentLabor.Application.Features.Registrations;
using StudentLabor.Application.Features.AI;
using StudentLabor.Application.Features.Recommendations;
using StudentLabor.Domain;
using StudentLabor.WebAPI;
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
    [HttpPost("password-recovery/email/request"), EnableRateLimiting("otp-email")]
    public async Task<IActionResult> RequestEmailOtp(EmailOtpRequestInput input,
        [FromServices] EmailPasswordRecoveryService recovery, CancellationToken ct)
    {
        await recovery.RequestOtpAsync(input, ct);
        return Accepted();
    }
    [HttpPost("password-recovery/email/verify"), EnableRateLimiting("otp-email")]
    public Task<EmailOtpVerifyDto> VerifyEmailOtp(EmailOtpVerifyInput input,
        [FromServices] EmailPasswordRecoveryService recovery, CancellationToken ct) =>
        recovery.VerifyOtpAsync(input, ct);
    [HttpPost("password-recovery/email/complete"), EnableRateLimiting("otp-email")]
    public async Task<IActionResult> CompleteEmailOtp(EmailOtpCompleteInput input,
        [FromServices] EmailPasswordRecoveryService recovery, CancellationToken ct)
    {
        await recovery.CompleteResetAsync(input, ct);
        return NoContent();
    }
    [HttpPost("login"), EnableRateLimiting("login"), SkipSessionRenewal]
    public async Task<LoginDto> Login(LoginInput input, CancellationToken ct)
    {
        var session = await service.LoginAsync(input, ct);
        SessionCookies.Issue(HttpContext, session);
        return session;
    }
    [HttpPost("change-password"), Authorize, EnableRateLimiting("change-password"), SkipSessionRenewal]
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
    [HttpPost("logout"), Authorize, SkipSessionRenewal]
    public IActionResult Logout()
    {
        SessionCookies.Clear(HttpContext);
        return NoContent();
    }
}

/// <summary>
/// Marks requests that must not keep a session alive: automatic polling and the calls that replace or end the session.
/// </summary>
[AttributeUsage(AttributeTargets.Method)]
public sealed class SkipSessionRenewalAttribute : Attribute;

public static class SessionCookies
{
    public const string RenewedTokenHeaderName = "X-Renewed-Token";
    public const string SessionCookieName = "sl_session";
    public const string CsrfCookieName = "sl_csrf";
    public const string CsrfHeaderName = "X-CSRF-Token";

    public static void Issue(HttpContext context, LoginDto session)
    {
        WriteSessionCookie(context, session.AccessToken, session.ExpiresAt);
        WriteCsrfCookie(context, session.ExpiresAt);
    }

    /// <summary>Extends the session of a user who is still working. The token was already validated by the pipeline.</summary>
    public static void RenewIfNeeded(HttpContext context, ISessionRenewer renewer)
    {
        var user = context.User;
        if (user.Identity?.IsAuthenticated != true ||
            !Guid.TryParse(user.FindFirstValue("sub"), out var userId) ||
            !Enum.TryParse<UserRole>(user.FindFirstValue(ClaimTypes.Role), out var role) ||
            !int.TryParse(user.FindFirstValue("session_version"), out var version) ||
            !long.TryParse(user.FindFirstValue("auth_time"), out var signedInAt) ||
            !long.TryParse(user.FindFirstValue("exp"), out var expiresAt))
            return;
        var renewed = renewer.TryRenew(userId, role, version,
            DateTimeOffset.FromUnixTimeSeconds(signedInAt), DateTimeOffset.FromUnixTimeSeconds(expiresAt));
        if (renewed is null) return;

        var usesHeader = context.Request.Headers.ContainsKey("Authorization");
        if (usesHeader) context.Response.Headers[RenewedTokenHeaderName] = renewed.AccessToken;
        // Another tab may have signed in with a different account; its cookie must stay untouched.
        if (usesHeader && CookieUserId(context.Request) != userId) return;
        WriteSessionCookie(context, renewed.AccessToken, renewed.ExpiresAt);
        context.Request.Cookies.TryGetValue(CsrfCookieName, out var csrf);
        WriteCsrfCookie(context, renewed.ExpiresAt, csrf);
    }

    private static Guid? CookieUserId(HttpRequest request)
    {
        if (!request.Cookies.TryGetValue(SessionCookieName, out var token)) return null;
        var handler = new JsonWebTokenHandler();
        return handler.CanReadToken(token) && Guid.TryParse(handler.ReadJsonWebToken(token).Subject, out var id) ? id : null;
    }

    private static void WriteSessionCookie(HttpContext context, string token, DateTimeOffset expiresAt) =>
        context.Response.Cookies.Append(SessionCookieName, token, new CookieOptions
        {
            HttpOnly = true,
            Secure = context.Request.IsHttps,
            SameSite = SameSiteMode.Lax,
            Expires = expiresAt,
            Path = "/",
            IsEssential = true
        });

    public static void EnsureCsrf(HttpContext context)
    {
        if (!context.Request.Headers.ContainsKey("Authorization") &&
            context.Request.Cookies.ContainsKey(SessionCookieName))
        {
            if (context.Request.Cookies.TryGetValue(CsrfCookieName, out var existing) && !string.IsNullOrWhiteSpace(existing))
                context.Response.Headers[CsrfHeaderName] = existing;
            else if (!context.Response.Headers.ContainsKey(CsrfHeaderName))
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

    private static void WriteCsrfCookie(HttpContext context, DateTimeOffset expiresAt, string? current = null)
    {
        var csrf = !string.IsNullOrWhiteSpace(current) ? current : Convert.ToBase64String(RandomNumberGenerator.GetBytes(32))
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
    [Audit("Sinh viên", "Cấp mã khôi phục", "password-reset")]
    public Task<IssuedCode> Issue(Guid id, CancellationToken ct) => service.IssueAsync(UserId, id, ct);

    [HttpDelete("{id:guid}")]
    [Audit("Sinh viên", "Hủy yêu cầu khôi phục", "password-reset")]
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
    public Task<StudentLabor.Application.Page<StudentDto>> List(string? search, int page = 1,
        string? faculty = null, string? className = null, CancellationToken ct = default) =>
        service.ListAsync(search, page, ct, faculty, className);
    [HttpGet("{id:guid}")] public Task<StudentDto> Get(Guid id, CancellationToken ct) => service.FindAsync(id, ct);
    [HttpGet("{id:guid}/registrations")]
    public Task<AdminStudentHistory> Registrations(Guid id, RegistrationStatus? status,
        int page = 1, bool reviewedOnly = false, CancellationToken ct = default) =>
        registrations.AdminHistoryAsync(id, status, page, ct, reviewedOnly);
    [HttpPost] [Audit("Sinh viên", "Tạo hồ sơ", "student")] public Task<StudentDto> Create(StudentInput input, CancellationToken ct) => service.CreateAsync(input, ct);
    [HttpPut("{id:guid}")] [Audit("Sinh viên", "Sửa hồ sơ", "student")] public Task<StudentDto> Update(Guid id, StudentUpdate input, CancellationToken ct) => service.UpdateAsync(id, input, ct);
    [HttpDelete("{id:guid}")]
    [Audit("Sinh viên", "Xóa hồ sơ", "student")]
    public async Task<IActionResult> Delete(Guid id, CancellationToken ct)
    {
        HttpContext.Items[AuditAttribute.NoteKey] = "Sinh viên: " + await service.DeleteAsync(id, ct);
        return NoContent();
    }
    [HttpPost("{id:guid}/verify-school-email")]
    [Audit("Sinh viên", "Xác minh email trường", "student")]
    public Task<StudentDto> VerifySchoolEmail(Guid id, CancellationToken ct) =>
        service.VerifySchoolEmailAsync(id, UserId, ct);
    [HttpDelete("{id:guid}/verify-school-email")]
    [Audit("Sinh viên", "Bỏ xác minh email trường", "student")]
    public Task<StudentDto> UnverifySchoolEmail(Guid id, CancellationToken ct) =>
        service.UnverifySchoolEmailAsync(id, ct);
    [HttpPost("{id:guid}/lock")]
    [Audit("Sinh viên", "Khóa tài khoản", "student")]
    public Task<StudentDto> Lock(Guid id, LockStudentInput input, CancellationToken ct) => service.LockAsync(id, input, ct);
    [HttpDelete("{id:guid}/lock")]
    [Audit("Sinh viên", "Mở khóa tài khoản", "student")]
    public Task<StudentDto> Unlock(Guid id, CancellationToken ct) => service.UnlockAsync(id, ct);
    [HttpGet("{id:guid}/completion")]
    public Task<LaborProgress> Completion(Guid id, [FromServices] CompletionService completion, CancellationToken ct) =>
        completion.ForStudentAsync(id, ct);
    [HttpPut("{id:guid}/labor-reduction")]
    [Audit("Sinh viên", "Đặt mức giảm lao động", "student")]
    public Task<LaborProgress> SetReduction(Guid id, ReductionInput input, [FromServices] CompletionService completion,
        CancellationToken ct) => completion.SetReductionAsync(UserId, id, input, ct);
    [HttpDelete("{id:guid}/labor-reduction")]
    [Audit("Sinh viên", "Bỏ mức giảm lao động", "student")]
    public Task<LaborProgress> RemoveReduction(Guid id, [FromServices] CompletionService completion, CancellationToken ct) =>
        completion.RemoveReductionAsync(UserId, id, ct);
    [HttpGet("{id:guid}/labor-reduction/history")]
    public Task<IReadOnlyList<ReductionDecisionDto>> ReductionHistory(Guid id, [FromServices] CompletionService completion,
        CancellationToken ct) => completion.ReductionHistoryAsync(id, ct);
    [HttpPost("{id:guid}/certificate")]
    [Audit("Giấy xác nhận", "Cấp giấy", "student")]
    public Task<CertificateDto> IssueCertificate(Guid id, [FromServices] CompletionService completion, CancellationToken ct) =>
        completion.IssueCertificateAsync(UserId, id, ct);

    [HttpGet("import/template")]
    public async Task<IActionResult> DownloadImportTemplate([FromServices] StudentImportService importService, CancellationToken ct)
    {
        var bytes = await importService.GenerateTemplateAsync(ct);
        return File(
            bytes,
            "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
            "mau-nhap-sinh-vien.xlsx");
    }

    [HttpPost("import/preview")]
    [RequestSizeLimit(StudentImportService.MaxFileBytes)]
    [RequestFormLimits(MultipartBodyLengthLimit = StudentImportService.MaxFileBytes)]
    public async Task<StudentImportPreviewDto> PreviewImport(
        IFormFile? file,
        [FromServices] StudentImportService importService,
        CancellationToken ct)
    {
        ValidateExcelUpload(file);
        await using var stream = file!.OpenReadStream();
        return await importService.PreviewAsync(stream, ct);
    }

    [HttpPost("import/confirm")]
    [RequestSizeLimit(StudentImportService.MaxFileBytes)]
    [RequestFormLimits(MultipartBodyLengthLimit = StudentImportService.MaxFileBytes)]
    [Audit("Sinh viên", "Nhập hàng loạt từ Excel", "student")]
    public async Task<StudentImportConfirmDto> ConfirmImport(
        IFormFile? file,
        [FromServices] StudentImportService importService,
        CancellationToken ct)
    {
        ValidateExcelUpload(file);
        await using var stream = file!.OpenReadStream();
        return await importService.ConfirmAsync(stream, ct);
    }

    private static void ValidateExcelUpload(IFormFile? file)
    {
        if (file is null || file.Length == 0)
            throw new AppException("INVALID_FILE", "Vui lòng chọn tệp Excel (.xlsx) hợp lệ.", 400);
        if (file.Length > StudentImportService.MaxFileBytes)
            throw new AppException("FILE_TOO_LARGE", "Tệp Excel vượt quá giới hạn 5 MB.", 413);
        if (!Path.GetExtension(file.FileName).Equals(".xlsx", StringComparison.OrdinalIgnoreCase))
            throw new AppException("INVALID_FILE_TYPE", "Chỉ chấp nhận tệp định dạng .xlsx.", 400);
    }
}
[Authorize(Roles = "Admin"), Route("api/admin/catalog")]
public sealed class CatalogAdminController(AcademicCatalogService service) : AuthenticatedController
{
    [HttpGet("faculties")]
    public Task<IReadOnlyList<AcademicFacultyDto>> Faculties(bool includeInactive = false, CancellationToken ct = default) =>
        service.ListFacultiesAsync(includeInactive, ct);

    [HttpPost("faculties")]
    [Audit("Danh mục", "Tạo khoa", "faculty")]
    public Task<AcademicFacultyDto> CreateFaculty(CreateFacultyInput input, CancellationToken ct) =>
        service.CreateFacultyAsync(input, ct);

    [HttpPut("faculties/{id:guid}/status")]
    [Audit("Danh mục", "Đổi trạng thái khoa", "faculty")]
    public async Task<AcademicFacultyDto> SetFacultyStatus(Guid id, SetCatalogStatusInput input, CancellationToken ct)
    {
        var updated = await service.SetFacultyStatusAsync(id, input.IsActive, ct);
        HttpContext.Items[AuditAttribute.NoteKey] = updated.IsActive
            ? $"Kích hoạt lại khoa: {updated.Name}"
            : $"Ngừng sử dụng khoa: {updated.Name}";
        return updated;
    }

    [HttpDelete("faculties/{id:guid}")]
    [Audit("Danh mục", "Xóa khoa", "faculty")]
    public async Task<IActionResult> DeleteFaculty(Guid id, CancellationToken ct)
    {
        HttpContext.Items[AuditAttribute.NoteKey] = "Khoa: " + await service.DeleteFacultyAsync(id, ct);
        return NoContent();
    }

    [HttpGet("classes")]
    public Task<IReadOnlyList<AcademicClassDto>> Classes(Guid? facultyId = null, bool includeInactive = false,
        CancellationToken ct = default) =>
        service.ListClassesAsync(facultyId, includeInactive, ct);

    [HttpPost("classes")]
    [Audit("Danh mục", "Tạo lớp", "class")]
    public Task<AcademicClassDto> CreateClass(CreateClassInput input, CancellationToken ct) =>
        service.CreateClassAsync(input, ct);

    [HttpPut("classes/{id:guid}/status")]
    [Audit("Danh mục", "Đổi trạng thái lớp", "class")]
    public async Task<AcademicClassDto> SetClassStatus(Guid id, SetCatalogStatusInput input, CancellationToken ct)
    {
        var updated = await service.SetClassStatusAsync(id, input.IsActive, ct);
        var label = $"{updated.Name} · {updated.FacultyName}";
        HttpContext.Items[AuditAttribute.NoteKey] = updated.IsActive
            ? $"Kích hoạt lại lớp: {label}"
            : $"Ngừng sử dụng lớp: {label}";
        return updated;
    }

    [HttpDelete("classes/{id:guid}")]
    [Audit("Danh mục", "Xóa lớp", "class")]
    public async Task<IActionResult> DeleteClass(Guid id, CancellationToken ct)
    {
        HttpContext.Items[AuditAttribute.NoteKey] = "Lớp: " + await service.DeleteClassAsync(id, ct);
        return NoContent();
    }

    [HttpGet("mismatches")]
    public Task<IReadOnlyList<CatalogMismatchDto>> Mismatches(CancellationToken ct) =>
        service.GetMismatchesAsync(ct);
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
    [Audit("Giấy xác nhận", "Ghi nhận đã nhận", "certificate")]
    public Task<CertificateDto> Collect(Guid id, CancellationToken ct) => service.CollectCertificateAsync(UserId, id, ct);
    [HttpPost("{id:guid}/revoke")]
    [Audit("Giấy xác nhận", "Thu hồi giấy", "certificate")]
    public Task<CertificateDto> Revoke(Guid id, RevokeCertificateInput input, CancellationToken ct) =>
        service.RevokeCertificateAsync(UserId, id, input, ct);
}
[Authorize(Roles = "Student"), Route("api/students/me")]
public sealed class StudentController(IdentityService identity, RegistrationService registrations) : AuthenticatedController
{
    [HttpGet] public Task<StudentDto> Profile(CancellationToken ct) => identity.MyProfileAsync(UserId, ct);
    [HttpGet("registrations")]
    public Task<StudentLabor.Application.Page<HistoryItem>> History(RegistrationStatus? status,
        int page = 1, DateOnly? from = null, DateOnly? to = null, CancellationToken ct = default,
        HistoryView? view = null) =>
        registrations.MyHistoryAsync(UserId, status, page, from, to, ct, view);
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
    [HttpPost] [Audit("Đợt lao động", "Tạo đợt", "activity")] public Task<ActivityDto> Create(ActivityInput input, CancellationToken ct) => service.CreateAsync(UserId, input, ct);
    [HttpPut("{id:guid}")] [Audit("Đợt lao động", "Sửa đợt", "activity")] public Task<ActivityDto> Update(Guid id, ActivityInput input, CancellationToken ct) => service.UpdateAsync(id, input, ct);
    [HttpDelete("{id:guid}")]
    [Audit("Đợt lao động", "Xóa đợt nháp", "activity")]
    public async Task<IActionResult> DeleteDraft(Guid id, CancellationToken ct)
    {
        HttpContext.Items[AuditAttribute.NoteKey] = "Tên đợt: " + await service.DeleteDraftAsync(id, ct);
        return NoContent();
    }
    [HttpPut("{id:guid}/session-credit")]
    [Audit("Đợt lao động", "Cài số buổi đợt cũ", "activity")]
    public Task<ActivityDto> ConfigureLegacySessions(Guid id, LegacySessionCreditInput input, CancellationToken ct) =>
        service.ConfigureLegacySessionsAsync(id, input, ct);
    [HttpPost("{id:guid}/open")] [Audit("Đợt lao động", "Mở đăng ký", "activity")] public Task<ActivityDto> Open(Guid id, CancellationToken ct) => service.TransitionAsync(id, ActivityStatus.Open, ct);
    [HttpPost("{id:guid}/close")] [Audit("Đợt lao động", "Đóng đăng ký", "activity")] public Task<ActivityDto> Close(Guid id, CancellationToken ct) => service.TransitionAsync(id, ActivityStatus.Closed, ct);
    [HttpPost("{id:guid}/complete")] [Audit("Đợt lao động", "Hoàn tất đợt", "activity")] public Task<ActivityDto> Complete(Guid id, CancellationToken ct) => service.TransitionAsync(id, ActivityStatus.Completed, ct);
    [HttpPost("{id:guid}/cancel")] [Audit("Đợt lao động", "Hủy đợt", "activity")] public Task<ActivityDto> Cancel(Guid id, CancelActivityInput input, CancellationToken ct) =>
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
    [Audit("Đăng ký", "Gán danh sách", "activity")]
    public Task<IReadOnlyList<AssignmentOutcome>> Assign(Guid id, AssignRegistrationsInput input, CancellationToken ct) =>
        registrations.AssignAsync(UserId, id, input, ct);
    [HttpPut("{id:guid}/registrations/{registrationId:guid}/attendance")]
    [Audit("Kết quả", "Điểm danh", "registration")]
    public Task<AttendanceDto> Mark(Guid id, Guid registrationId, AttendanceInput input, CancellationToken ct) =>
        participation.MarkAsync(UserId, id, registrationId, input.Status, ct);
    [HttpPost("{id:guid}/registrations/{registrationId:guid}/remove")]
    [Audit("Đăng ký", "Loại sinh viên", "registration")]
    public Task<RegistrationDto> Remove(Guid id, Guid registrationId, RemoveRegistrationInput input, CancellationToken ct) =>
        registrations.RemoveAsync(UserId, id, registrationId, input, ct);
    [HttpPost("{id:guid}/registrations/{registrationId:guid}/attendance/reset")]
    [Audit("Kết quả", "Đặt lại điểm danh", "registration")]
    public Task<AttendanceDto?> ResetAttendance(Guid id, Guid registrationId,
        [FromBody(EmptyBodyBehavior = EmptyBodyBehavior.Allow)] AttendanceResetInput? input, CancellationToken ct) =>
        participation.ResetAsync(UserId, id, registrationId, input ?? new(null), ct);
    [HttpPost("{id:guid}/registrations/{registrationId:guid}/restore")]
    [Audit("Đăng ký", "Khôi phục đăng ký", "registration")]
    public Task<RegistrationDto> Restore(Guid id, Guid registrationId, CancellationToken ct) =>
        registrations.RestoreAsync(UserId, id, registrationId, ct);
    [HttpPost("{id:guid}/weather")]
    [Audit("Kết quả", "Ghi nhận mưa", "activity")]
    public Task<WeatherDto> RecordWeather(Guid id, WeatherInput input, CancellationToken ct) =>
        participation.RecordWeatherAsync(UserId, id, input, ct);
    [HttpDelete("{id:guid}/weather")]
    [Audit("Kết quả", "Hoàn tác ghi nhận mưa", "activity")]
    public Task<WeatherUndoDto> UndoWeather(Guid id, CancellationToken ct) => participation.UndoWeatherAsync(id, ct);
    [HttpPut("{id:guid}/registrations/{registrationId:guid}/area-leader")]
    [Audit("Đăng ký", "Chọn/bỏ trưởng khu vực", "registration")]
    public Task<AreaLeaderDto> SetAreaLeader(Guid id, Guid registrationId, AreaLeaderInput input, CancellationToken ct) =>
        participation.SetAreaLeaderAsync(id, registrationId, input, ct);
    [HttpPut("{id:guid}/registrations/work-area")]
    [Audit("Đăng ký", "Chia khu vực", "activity")]
    public Task<WorkAreaDto> AssignWorkArea(Guid id, WorkAreaInput input, CancellationToken ct) =>
        participation.AssignWorkAreaAsync(id, input, ct);
    [HttpPost("{id:guid}/work-areas/inspect")]
    [Audit("Kết quả", "Kiểm tra khu vực", "activity")]
    public Task<InspectionDto> InspectWorkArea(Guid id, InspectWorkAreaInput input, CancellationToken ct) =>
        participation.InspectWorkAreaAsync(UserId, id, input, ct);
    [HttpPost("{id:guid}/results/confirm-present")]
    [Audit("Kết quả", "Công nhận người có mặt", "activity")]
    public Task<BulkConfirmDto> ConfirmPresent(Guid id, CancellationToken ct) =>
        participation.ConfirmPresentAsync(UserId, id, ct);
    [HttpPost("{id:guid}/attendance/mark-unrecorded-absent")]
    [Audit("Kết quả", "Ghi vắng người chưa điểm danh", "activity")]
    public Task<BulkAbsenceDto> MarkUnrecordedAbsent(Guid id, CancellationToken ct) =>
        participation.MarkUnrecordedAbsentAsync(UserId, id, ct);
    [HttpPut("{id:guid}/registrations/{registrationId:guid}/attendance/visit")]
    [Audit("Kết quả", "Ghi giờ vào/ra", "registration")]
    public Task<AttendanceDto> RecordVisit(Guid id, Guid registrationId, AttendanceVisitInput input, CancellationToken ct) =>
        participation.RecordVisitAsync(UserId, id, registrationId, input, ct);
    [HttpPost("{id:guid}/registrations/{registrationId:guid}/confirm")]
    [Audit("Kết quả", "Công nhận buổi", "registration")]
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
    public Task<StudentLabor.Application.Page<ActivityDto>> List([FromQuery] ActivityFilter filter, CancellationToken ct,
        bool availableOnly = false) => availableOnly
            ? registrations.AvailableActivitiesAsync(UserId, filter, ct)
            : registrations.ListForStudentAsync(UserId, filter, ct);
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

    [HttpGet("registrations")]
    public Task<StudentLabor.Application.Page<DashboardRegistration>> Registrations(
        CancellationToken ct, bool completedOnly = false, int page = 1) =>
        service.DashboardRegistrationsAsync(completedOnly, page, ct);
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
