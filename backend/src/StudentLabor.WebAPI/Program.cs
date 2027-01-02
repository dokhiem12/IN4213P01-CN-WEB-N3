using System.Data.Common;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json.Serialization;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Mvc;
using Microsoft.IdentityModel.Tokens;
using Scalar.AspNetCore;
using StudentLabor.Application;
using StudentLabor.Application.Features.AI;
using StudentLabor.Application.Features.Identity;
using StudentLabor.Infrastructure;
using StudentLabor.WebAPI.Controllers;

var builder = WebApplication.CreateBuilder(args);
builder.Logging.ClearProviders();
builder.Logging.AddConsole();
var signingKey = builder.Configuration["Jwt:SigningKey"] ?? "";
if (Encoding.UTF8.GetByteCount(signingKey) < 32)
    throw new InvalidOperationException("Jwt:SigningKey must contain at least 32 UTF-8 bytes.");
builder.Services.AddInfrastructure(builder.Configuration);
if (!args.Any(x => x is "--migrate" or "--seed" or "--ingest" or "--encrypt-dev-keys"))
    builder.Services.AddHostedService<StudentLabor.WebAPI.ReminderWorker>();
builder.Services.AddControllers().AddJsonOptions(options =>
{
    options.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter(allowIntegerValues: false));
    options.JsonSerializerOptions.UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow;
});
builder.Services.AddOpenApi();
builder.Services.Configure<ApiBehaviorOptions>(options => options.InvalidModelStateResponseFactory = context =>
    new BadRequestObjectResult(new { code = "VALIDATION_ERROR", message = "Dữ liệu yêu cầu không hợp lệ.",
        traceId = context.HttpContext.TraceIdentifier,
        fieldErrors = context.ModelState.Where(x => x.Value?.Errors.Count > 0)
            .ToDictionary(x => x.Key, _ => new[] { "Kiểm tra kiểu dữ liệu, trường bắt buộc và định dạng." }) }));
builder.Services.AddProblemDetails();
var protection = builder.Services.AddDataProtection();
var developmentKeyDirectory = Path.Combine(builder.Environment.ContentRootPath, ".local", "data-protection", Environment.UserName);
if (builder.Environment.IsDevelopment())
{
    protection.PersistKeysToFileSystem(new DirectoryInfo(developmentKeyDirectory));
    if (OperatingSystem.IsWindows()) protection.ProtectKeysWithDpapi();
}
builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer(options =>
{
    options.MapInboundClaims = false;
    options.Events = new JwtBearerEvents
    {
        OnMessageReceived = context =>
        {
            if (string.IsNullOrEmpty(context.Token) &&
                !context.Request.Headers.ContainsKey("Authorization") &&
                context.Request.Cookies.TryGetValue(SessionCookies.SessionCookieName, out var cookieToken) &&
                !string.IsNullOrWhiteSpace(cookieToken))
            {
                context.Token = cookieToken;
            }
            return Task.CompletedTask;
        },
        OnTokenValidated = async context =>
        {
            var principal = context.Principal!;
            // Existing tokens predate session versions and are valid only until the first reset.
            if (!Guid.TryParse(principal.FindFirstValue("sub"), out var userId) ||
                !int.TryParse(principal.FindFirstValue("session_version") ?? "0", out var version) ||
                !await context.HttpContext.RequestServices.GetRequiredService<PasswordResetService>()
                    .IsCurrentSessionAsync(userId, version, context.HttpContext.RequestAborted))
                context.Fail("Session is no longer valid.");
        }
    };
    options.TokenValidationParameters = new()
    {
        ValidateIssuer = true,
        ValidIssuer = builder.Configuration["Jwt:Issuer"],
        ValidateAudience = true,
        ValidAudience = builder.Configuration["Jwt:Audience"],
        ValidateLifetime = true,
        ClockSkew = TimeSpan.FromSeconds(10),
        ValidateIssuerSigningKey = true,
        IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(signingKey)),
        RoleClaimType = ClaimTypes.Role,
        NameClaimType = "sub"
    };
});
builder.Services.AddAuthorization();
builder.Services.AddCors(options => options.AddDefaultPolicy(policy => policy
    .WithOrigins(builder.Configuration.GetSection("Cors:Origins").Get<string[]>() ?? ["http://localhost:3000"])
    .AllowAnyHeader().AllowAnyMethod().AllowCredentials().WithExposedHeaders("Retry-After", SessionCookies.CsrfHeaderName, SessionCookies.RenewedTokenHeaderName)));
builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = 429;
    options.OnRejected = (context, _) =>
    {
        var retryAfterSeconds = context.Lease.TryGetMetadata(MetadataName.RetryAfter, out var retryAfter)
            ? Math.Max(1, (int)Math.Ceiling(retryAfter.TotalSeconds))
            : 60;
        context.HttpContext.Response.Headers.RetryAfter = retryAfterSeconds
            .ToString(System.Globalization.CultureInfo.InvariantCulture);
        context.HttpContext.Items["RetryAfterSeconds"] = retryAfterSeconds;
        return ValueTask.CompletedTask;
    };
    options.GlobalLimiter = PartitionedRateLimiter.Create<HttpContext, string>(context =>
    {
        var config = context.RequestServices.GetRequiredService<IConfiguration>();
        var userId = context.User.FindFirstValue("sub");
        if (!string.IsNullOrEmpty(userId))
        {
            // A busy dashboard must not consume the requests needed to clear the session cookie.
            if (HttpMethods.IsPost(context.Request.Method) && context.Request.Path.Equals("/api/auth/logout", StringComparison.OrdinalIgnoreCase))
                return RateLimitPartition.GetFixedWindowLimiter("logout:" + userId,
                    _ => new() { PermitLimit = 10, Window = TimeSpan.FromMinutes(1) });
            var authenticatedLimit = config.GetValue("RateLimiting:AuthenticatedPermitLimit", 300);
            return RateLimitPartition.GetFixedWindowLimiter("user:" + userId,
                _ => new() { PermitLimit = authenticatedLimit, Window = TimeSpan.FromMinutes(1) });
        }
        var anonymousLimit = config.GetValue("RateLimiting:AnonymousPermitLimit", 300);
        var ip = context.Connection.RemoteIpAddress?.ToString() ?? "local";
        return RateLimitPartition.GetFixedWindowLimiter("anon:" + ip,
            _ => new() { PermitLimit = anonymousLimit, Window = TimeSpan.FromMinutes(1) });
    });
    options.AddPolicy("recovery", context => RateLimitPartition.GetFixedWindowLimiter(context.Connection.RemoteIpAddress?.ToString() ?? "local",
        _ => new() { PermitLimit = 60, Window = TimeSpan.FromMinutes(1) }));
    options.AddPolicy("reset", context => RateLimitPartition.GetFixedWindowLimiter(context.Connection.RemoteIpAddress?.ToString() ?? "local",
        _ => new() { PermitLimit = 60, Window = TimeSpan.FromMinutes(1) }));
    options.AddPolicy("otp-email", context => RateLimitPartition.GetFixedWindowLimiter(context.Connection.RemoteIpAddress?.ToString() ?? "local",
        _ => new() { PermitLimit = 60, Window = TimeSpan.FromMinutes(1) }));
    options.AddPolicy("change-password", context => RateLimitPartition.GetFixedWindowLimiter(
        context.User.FindFirstValue("sub") ?? context.Connection.RemoteIpAddress?.ToString() ?? "local",
        _ => new() { PermitLimit = 6, Window = TimeSpan.FromMinutes(1) }));
    options.AddPolicy("login", context =>
    {
        var loginIpLimit = context.RequestServices.GetRequiredService<IConfiguration>()
            .GetValue("RateLimiting:LoginIpPermitLimit", 120);
        return RateLimitPartition.GetFixedWindowLimiter(context.Connection.RemoteIpAddress?.ToString() ?? "local",
            _ => new() { PermitLimit = loginIpLimit, Window = TimeSpan.FromMinutes(1) });
    });
    options.AddPolicy("chat", context => RateLimitPartition.GetFixedWindowLimiter(context.User.FindFirstValue("sub") ?? "anonymous",
        _ => new() { PermitLimit = 12, Window = TimeSpan.FromMinutes(1) }));
    options.AddPolicy("qr-check-in", context => RateLimitPartition.GetFixedWindowLimiter(
        context.User.FindFirstValue("sub") ?? context.Connection.RemoteIpAddress?.ToString() ?? "anonymous",
        _ => new() { PermitLimit = 15, Window = TimeSpan.FromMinutes(1) }));
});
builder.WebHost.ConfigureKestrel(options => options.Limits.MaxRequestBodySize = 32_768);
var app = builder.Build();
if (args.Contains("--encrypt-dev-keys"))
{
    if (!app.Environment.IsDevelopment() || !OperatingSystem.IsWindows())
        throw new InvalidOperationException("Key encryption requires Windows Development.");
    var count = StudentLabor.Infrastructure.Authentication.DevelopmentKeyProtection.EncryptExistingKeys(developmentKeyDirectory);
    app.Logger.LogInformation("Encrypted {Count} existing development key files with current-user DPAPI.", count);
    return;
}
app.Use(async (context, next) =>
{
    context.Response.Headers.CacheControl = "no-store";
    try { await next(context); }
    catch (OperationCanceledException) when (context.RequestAborted.IsCancellationRequested) { }
    catch (BadHttpRequestException badHttp)
    {
        context.Response.StatusCode = badHttp.StatusCode;
        var isTooLarge = badHttp.StatusCode == StatusCodes.Status413PayloadTooLarge;
        var message = isTooLarge
            ? "Dữ liệu gửi lên vượt quá dung lượng cho phép."
            : "Yêu cầu không hợp lệ.";
        await context.Response.WriteAsJsonAsync(new
        {
            type = "about:blank",
            title = message,
            status = context.Response.StatusCode,
            code = isTooLarge ? "PAYLOAD_TOO_LARGE" : "BAD_REQUEST",
            message,
            traceId = context.TraceIdentifier
        });
    }
    catch (Exception error)
    {
        var known = error as AppException;
        // PostgreSQL cannot store the NUL character, so it refuses such text. That is bad input, not a server fault.
        if ((error as DbException ?? error.InnerException as DbException)?.SqlState is "22021" or "22P05")
            known = new("VALIDATION_ERROR", "Dữ liệu chứa ký tự không hợp lệ.", 400);
        if (known is null) app.Logger.LogError("Unhandled request failure {TraceId} {ErrorType}", context.TraceIdentifier, error.GetType().Name);
        context.Response.StatusCode = known?.Status ?? 500;
        if (known?.RetryAfterSeconds is { } retryAfter && retryAfter > 0)
            context.Response.Headers.RetryAfter = retryAfter.ToString(System.Globalization.CultureInfo.InvariantCulture);
        await context.Response.WriteAsJsonAsync(new
        {
            type = "about:blank",
            title = known?.Message ?? "Có lỗi hệ thống. Vui lòng thử lại.",
            status = context.Response.StatusCode,
            code = known?.Code ?? "INTERNAL_ERROR",
            message = known?.Message ?? "Có lỗi hệ thống. Vui lòng thử lại.",
            traceId = context.TraceIdentifier,
            fieldErrors = known?.FieldErrors,
            retryAfterSeconds = known?.RetryAfterSeconds
        });
    }
});
app.UseCors();
app.UseStatusCodePages(async context =>
{
    var status = context.HttpContext.Response.StatusCode;
    int? retryAfterSeconds = status == 429 && context.HttpContext.Items["RetryAfterSeconds"] is int seconds
        ? seconds
        : null;
    await context.HttpContext.Response.WriteAsJsonAsync(new {
        code = status switch
        {
            401 => "UNAUTHENTICATED",
            403 => "FORBIDDEN",
            413 => "PAYLOAD_TOO_LARGE",
            429 => "RATE_LIMITED",
            _ => "REQUEST_FAILED"
        },
        message = status switch
        {
            401 => "Vui lòng đăng nhập.",
            403 => "Bạn không có quyền truy cập.",
            413 => "Dữ liệu gửi lên vượt quá dung lượng cho phép.",
            429 => retryAfterSeconds is > 0
                ? $"Bạn đã gửi quá nhiều yêu cầu. Vui lòng thử lại sau {retryAfterSeconds} giây."
                : "Bạn đã gửi nhiều yêu cầu. Vui lòng thử lại sau.",
            _ => "Yêu cầu chưa thể xử lý."
        },
        traceId = context.HttpContext.TraceIdentifier,
        retryAfterSeconds
    });
});
app.UseAuthentication();
app.UseRateLimiter();
app.UseAuthorization();
app.Use(async (context, next) =>
{
    var limitMeta = context.GetEndpoint()?.Metadata.GetMetadata<Microsoft.AspNetCore.Http.Metadata.IRequestSizeLimitMetadata>();
    var maxBytes = limitMeta is null ? 32_768L : limitMeta.MaxRequestBodySize;
    if (maxBytes.HasValue && context.Request.ContentLength is long contentLength && contentLength > maxBytes.Value)
    {
        context.Response.StatusCode = StatusCodes.Status413PayloadTooLarge;
        return;
    }
    if (SessionCookies.RequiresCsrfCheck(context.Request) &&
        context.User.Identity?.IsAuthenticated == true &&
        !SessionCookies.HasValidCsrf(context.Request))
    {
        context.Response.StatusCode = 403;
        await context.Response.WriteAsJsonAsync(new
        {
            type = "about:blank",
            title = "Phiên làm việc không hợp lệ hoặc thiếu mã bảo vệ CSRF.",
            status = 403,
            code = "CSRF_INVALID",
            message = "Phiên làm việc không hợp lệ hoặc thiếu mã bảo vệ CSRF. Vui lòng tải lại trang.",
            traceId = context.TraceIdentifier
        });
        return;
    }
    if (context.GetEndpoint()?.Metadata.GetMetadata<SkipSessionRenewalAttribute>() is null)
        SessionCookies.RenewIfNeeded(context, context.RequestServices.GetRequiredService<ISessionRenewer>());
    await next(context);
});
app.MapControllers();
if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
    app.MapScalarApiReference();
}
app.MapGet("/health", () => Results.Ok(new { status = "ok" }));
if (args.Contains("--migrate") || args.Contains("--seed"))
{
    if (!app.Environment.IsDevelopment()) throw new InvalidOperationException("Demo commands require Development.");
    await DependencyInjection.InitializeAsync(app.Services, args.Contains("--migrate"), args.Contains("--seed"), CancellationToken.None);
    return;
}
if (args.Contains("--ingest"))
{
    if (!app.Environment.IsDevelopment()) throw new InvalidOperationException("Ingest requires Development.");
    using var scope = app.Services.CreateScope();
    var path = builder.Configuration["KnowledgeFile"] ?? throw new InvalidOperationException("Configure KnowledgeFile.");
    var count = await scope.ServiceProvider.GetRequiredService<KnowledgeService>().IngestAsync(
        new("demo-process", "Quy trình lao động DEMO", "1.9", true, await File.ReadAllTextAsync(path)), CancellationToken.None);
    app.Logger.LogInformation("Indexed {Count} chunks", count);
    return;
}
await app.RunAsync();

public partial class Program { }
