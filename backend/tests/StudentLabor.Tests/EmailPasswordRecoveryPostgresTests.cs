using System.Collections.Concurrent;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using StudentLabor.Application;
using StudentLabor.Application.Features.Identity;
using StudentLabor.Domain;
using StudentLabor.Infrastructure.Persistence;
using Xunit;

namespace StudentLabor.Tests;

[Trait("Category", "Postgres")]
public sealed class EmailPasswordRecoveryPostgresTests : IAsyncLifetime
{
    private readonly PostgresTestDatabase database = new();
    private readonly RecordingEmailSender emailSender = new();
    private WebApplicationFactory<Program> factory = null!;
    private HttpClient client = null!;
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() }
    };

    public async Task InitializeAsync()
    {
        await database.InitializeAsync();
        factory = new ApiTestFactory(database).WithWebHostBuilder(builder =>
        {
            builder.ConfigureAppConfiguration((_, config) =>
            {
                config.AddInMemoryCollection(new Dictionary<string, string?>
                {
                    ["PasswordRecovery:AllowedEmailDomains:0"] = "example.edu"
                });
            });
            builder.ConfigureServices(services =>
            {
                services.RemoveAll<IEmailSender>();
                services.AddSingleton<IEmailSender>(emailSender);
                services.RemoveAll<PasswordRecoverySettings>();
                services.AddSingleton(new PasswordRecoverySettings(["example.edu"]));
            });
        });
        client = factory.CreateClient();
    }

    public async Task DisposeAsync()
    {
        client.Dispose();
        await factory.DisposeAsync();
        await database.DisposeAsync();
    }

    private async Task<LoginDto> LoginAsync(string username, string? password = null)
    {
        var response = await client.PostAsJsonAsync("/api/auth/login", new
        {
            username,
            password = password ?? database.Configuration["Demo:Password"]
        });
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<LoginDto>(JsonOptions))!;
    }

    private async Task<HttpResponseMessage> AuthedAsync(HttpMethod method, string path, string token, object? body = null)
    {
        using var req = new HttpRequestMessage(method, path);
        req.Headers.Authorization = new("Bearer", token);
        if (body is not null) req.Content = JsonContent.Create(body);
        return await client.SendAsync(req);
    }

    [Fact]
    public async Task OTP08_OTP13_ConcurrentVerifyAndCompleteSucceedOnceAndResetTokenCannotAccessProfile()
    {
        var admin = await LoginAsync("admin");
        var studentId = await database.Use<LaborDbContext, Guid>(db =>
            db.Students.Where(x => x.StudentCode == "DEMO001").Select(x => x.Id).SingleAsync());
        var oldSession = await LoginAsync("sinhvien1");

        // Admin verifies DEMO001 school email (demo001@example.edu from DemoSeed).
        var verifyEmailRes = await AuthedAsync(HttpMethod.Post, $"/api/admin/students/{studentId}/verify-school-email", admin.AccessToken);
        verifyEmailRes.EnsureSuccessStatusCode();

        // Request OTP -> 202 and sends 1 email, zero Admin notifications created.
        var notifBefore = await database.Use<LaborDbContext, int>(db =>
            db.Notifications.CountAsync(x => x.Type == NotificationType.PasswordResetRequested));
        var reqRes = await client.PostAsJsonAsync("/api/auth/password-recovery/email/request", new { studentCode = "DEMO001" });
        Assert.Equal(HttpStatusCode.Accepted, reqRes.StatusCode);
        var sent = Assert.Single(emailSender.SentOtps);
        var notifAfter = await database.Use<LaborDbContext, int>(db =>
            db.Notifications.CountAsync(x => x.Type == NotificationType.PasswordResetRequested));
        Assert.Equal(notifBefore, notifAfter);

        // OTP08: Two concurrent verify calls with the same OTP -> exactly one 200, one 400/409.
        var verifyTasks = await Task.WhenAll(
            client.PostAsJsonAsync("/api/auth/password-recovery/email/verify", new { studentCode = "DEMO001", otp = sent.Otp }),
            client.PostAsJsonAsync("/api/auth/password-recovery/email/verify", new { studentCode = "DEMO001", otp = sent.Otp }));
        var okVerify = Assert.Single(verifyTasks, r => r.StatusCode == HttpStatusCode.OK);
        Assert.Single(verifyTasks, r => r.StatusCode is HttpStatusCode.BadRequest or HttpStatusCode.Conflict);
        var tokenDto = (await okVerify.Content.ReadFromJsonAsync<EmailOtpVerifyDto>(JsonOptions))!;

        // OTP13: ResetToken cannot be used as Bearer token on authenticated profile API.
        var profileWithResetToken = await AuthedAsync(HttpMethod.Get, "/api/students/me", tokenDto.ResetToken);
        Assert.Equal(HttpStatusCode.Unauthorized, profileWithResetToken.StatusCode);

        // OTP08: Two concurrent complete calls with the same resetToken -> exactly one 204.
        var completeTasks = await Task.WhenAll(
            client.PostAsJsonAsync("/api/auth/password-recovery/email/complete", new { resetToken = tokenDto.ResetToken, newPassword = "newpass6" }),
            client.PostAsJsonAsync("/api/auth/password-recovery/email/complete", new { resetToken = tokenDto.ResetToken, newPassword = "newpass6" }));
        Assert.Single(completeTasks, r => r.StatusCode == HttpStatusCode.NoContent);
        Assert.Single(completeTasks, r => r.StatusCode is HttpStatusCode.BadRequest or HttpStatusCode.Conflict);

        // Old JWT is invalidated, new password logs in.
        var staleProfile = await AuthedAsync(HttpMethod.Get, "/api/students/me", oldSession.AccessToken);
        Assert.Equal(HttpStatusCode.Unauthorized, staleProfile.StatusCode);
        var relogin = await LoginAsync("sinhvien1", "newpass6");
        Assert.NotEmpty(relogin.AccessToken);
    }

    [Fact]
    public async Task OTP09_OTP11_DuplicateManualRequestsDoNotDuplicateAdminNotificationsAndEmailEditRevokesOtp()
    {
        var admin = await LoginAsync("admin");
        var studentId = await database.Use<LaborDbContext, Guid>(db =>
            db.Students.Where(x => x.StudentCode == "DEMO002").Select(x => x.Id).SingleAsync());

        // Verify email and request OTP.
        (await AuthedAsync(HttpMethod.Post, $"/api/admin/students/{studentId}/verify-school-email", admin.AccessToken)).EnsureSuccessStatusCode();
        Assert.Equal(HttpStatusCode.Accepted,
            (await client.PostAsJsonAsync("/api/auth/password-recovery/email/request", new { studentCode = "DEMO002" })).StatusCode);
        var otp = emailSender.SentOtps.Last().Otp;

        // Editing school email clears verification and revokes OTP.
        var updateRes = await AuthedAsync(HttpMethod.Put, $"/api/admin/students/{studentId}", admin.AccessToken,
            new StudentUpdate("Sinh viên B (DEMO)", "DEMO01", "CNTT (DEMO)", SchoolEmail: "demo002-new@example.edu"));
        updateRes.EnsureSuccessStatusCode();
        var updatedStudent = (await updateRes.Content.ReadFromJsonAsync<StudentDto>(JsonOptions))!;
        Assert.Null(updatedStudent.SchoolEmailVerifiedAt);
        Assert.Equal(HttpStatusCode.BadRequest,
            (await client.PostAsJsonAsync("/api/auth/password-recovery/email/verify", new { studentCode = "DEMO002", otp })).StatusCode);

        // N02 manual forgot-password repeated twice creates only 1 notification per Admin (no duplicates on repeat).
        var adminCount = await database.Use<LaborDbContext, int>(db =>
            db.Users.CountAsync(x => x.Role == UserRole.Admin));
        var beforeCount = await database.Use<LaborDbContext, int>(db =>
            db.Notifications.CountAsync(x => x.Type == NotificationType.PasswordResetRequested && x.Message.Contains("DEMO002")));
        Assert.Equal(HttpStatusCode.Accepted,
            (await client.PostAsJsonAsync("/api/auth/forgot-password", new { studentCode = "DEMO002" })).StatusCode);
        Assert.Equal(HttpStatusCode.Accepted,
            (await client.PostAsJsonAsync("/api/auth/forgot-password", new { studentCode = "DEMO002" })).StatusCode);
        var afterCount = await database.Use<LaborDbContext, int>(db =>
            db.Notifications.CountAsync(x => x.Type == NotificationType.PasswordResetRequested && x.Message.Contains("DEMO002")));
        Assert.Equal(beforeCount + adminCount, afterCount);
    }

    private sealed class RecordingEmailSender : IEmailSender
    {
        public bool IsConfigured => true;
        public ConcurrentQueue<(string ToEmail, string Otp)> SentOtps { get; } = new();
        public ConcurrentQueue<string> SentNotices { get; } = new();

        public Task SendPasswordResetOtpAsync(string toEmail, string otpCode, TimeSpan validFor, CancellationToken ct)
        {
            SentOtps.Enqueue((toEmail, otpCode));
            return Task.CompletedTask;
        }

        public Task SendPasswordChangedNoticeAsync(string toEmail, CancellationToken ct)
        {
            SentNotices.Enqueue(toEmail);
            return Task.CompletedTask;
        }
    }
}
