using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using StudentLabor.Application;
using StudentLabor.Application.Features.Activities;
using StudentLabor.Application.Features.ClassRequests;
using StudentLabor.Application.Features.Identity;
using StudentLabor.Application.Features.Registrations;
using StudentLabor.Domain;
using StudentLabor.Infrastructure.Persistence;
using Xunit;

namespace StudentLabor.Tests;

[Trait("Category", "Postgres")]
public sealed class AccountLockPostgresTests(ApiTestFixture fixture) : IClassFixture<ApiTestFixture>
{
    private const string Password = "Generated-test-password";
    private PostgresTestDatabase Database => fixture.Database;

    [Fact]
    public async Task LockingEndsTheSessionAndBlocksEveryWayBackInUntilUnlocked()
    {
        var (studentId, _, code, username) = await StudentAsync();
        var session = (await LoginAsync(username)).Token!;
        Assert.Equal(HttpStatusCode.OK, (await SendAsync(HttpMethod.Get, "/api/students/me", session)).StatusCode);
        await fixture.Client.PostAsJsonAsync("/api/auth/forgot-password", new { studentCode = code });
        Assert.Equal(1, await ResetRequestsAsync(studentId));

        var admin = (await fixture.LoginAsync()).AccessToken;
        var path = $"/api/admin/students/{studentId}/lock";
        Assert.Equal(HttpStatusCode.Forbidden, (await SendAsync(HttpMethod.Post, path, session, new { reason = "x" })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await SendAsync(HttpMethod.Post, path, admin, new { reason = " " })).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await SendAsync(HttpMethod.Post, path, admin, new { reason = "Đã nghỉ học DEMO" })).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await SendAsync(HttpMethod.Post, path, admin, new { reason = "Lần hai" })).StatusCode);

        Assert.Equal(HttpStatusCode.Unauthorized, (await SendAsync(HttpMethod.Get, "/api/students/me", session)).StatusCode);
        var blocked = await LoginAsync(username);
        Assert.Equal((HttpStatusCode.Forbidden, "ACCOUNT_LOCKED"), (blocked.Status, blocked.Code));
        // Only someone who knows the password learns that the account is locked.
        Assert.Equal("INVALID_CREDENTIALS", (await LoginAsync(username, "wrong-password")).Code);
        var forgot = await fixture.Client.PostAsJsonAsync("/api/auth/forgot-password", new { studentCode = code });
        Assert.Equal(HttpStatusCode.Accepted, forgot.StatusCode);
        Assert.Equal(0, await ResetRequestsAsync(studentId));

        Assert.Equal(HttpStatusCode.OK, (await SendAsync(HttpMethod.Delete, path, admin)).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await SendAsync(HttpMethod.Delete, path, admin)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await LoginAsync(username)).Status);
        Assert.Equal(HttpStatusCode.Unauthorized, (await SendAsync(HttpMethod.Get, "/api/students/me", session)).StatusCode);

        var audit = await Database.Use<LaborDbContext, List<AuditLog>>(db =>
            db.Set<AuditLog>().Where(x => x.TargetId == studentId).OrderBy(x => x.At).ToListAsync());
        Assert.Equal(["Khóa tài khoản", "Mở khóa tài khoản"], audit.Select(x => x.Action).Order());
        Assert.Contains(audit, x => x.Reason == "Đã nghỉ học DEMO");
    }

    [Fact]
    public async Task LockedStudentKeepsHistoryButCannotBeEnrolledOrRepresentTheClass()
    {
        var (studentId, userId, code, _) = await StudentAsync();
        var (otherId, otherUserId, _, _) = await StudentAsync();
        var start = Database.Clock.GetUtcNow().AddDays(20);
        var past = await ActivityAsync(start);
        await Database.Use<RegistrationService, RegistrationDto>(x => x.RegisterAsync(userId, past, default));
        await Database.Use<ClassRequestService, StudentDto>(async x =>
        {
            foreach (var current in await Database.Use<LaborDbContext, List<Guid>>(db =>
                         db.Students.Where(s => s.ClassName == "TEST" && s.IsClassRepresentative).Select(s => s.Id).ToListAsync()))
                await x.SetRepresentativeAsync(current, new(false), default);
            return await x.SetRepresentativeAsync(studentId, new(true), default);
        });

        var locked = await Database.Use<IdentityService, StudentDto>(x => x.LockAsync(studentId, new("Đã nghỉ học DEMO"), default));
        Assert.False(locked.IsClassRepresentative);
        Assert.Equal(1, await Database.Use<LaborDbContext, int>(db => db.Registrations.CountAsync(x => x.StudentId == studentId)));

        // The class can appoint somebody else, but not the locked student.
        await Database.Use<ClassRequestService, StudentDto>(x => x.SetRepresentativeAsync(otherId, new(true), default));
        await Database.Use<ClassRequestService, StudentDto>(x => x.SetRepresentativeAsync(otherId, new(false), default));
        var error = await Assert.ThrowsAsync<AppException>(() =>
            Database.Use<ClassRequestService, StudentDto>(x => x.SetRepresentativeAsync(studentId, new(true), default)));
        Assert.Equal("STUDENT_LOCKED", error.Code);

        await Database.Use<ClassRequestService, StudentDto>(x => x.SetRepresentativeAsync(otherId, new(true), default));
        var classmates = await Database.Use<ClassRequestService, Page<ClassmateDto>>(x => x.ClassmatesAsync(otherUserId, code, 1, default));
        Assert.Empty(classmates.Items);

        var next = await ActivityAsync(start.AddDays(7));
        var outcome = Assert.Single(await Database.Use<RegistrationService, IReadOnlyList<AssignmentOutcome>>(x =>
            x.AssignAsync(Database.AdminId, next, new([code]), default)));
        Assert.Equal("STUDENT_LOCKED", outcome.Code);
        Assert.Equal("ACCOUNT_LOCKED", (await Assert.ThrowsAsync<AppException>(() =>
            Database.Use<RegistrationService, RegistrationDto>(x => x.RegisterAsync(userId, next, default)))).Code);
    }

    private async Task<(Guid Id, Guid UserId, string Code, string Username)> StudentAsync()
    {
        var student = await Database.CreateStudent();
        return await Database.Use<LaborDbContext, (Guid, Guid, string, string)>(async db =>
        {
            var row = await db.Students.SingleAsync(x => x.Id == student.Id);
            return (row.Id, row.UserId, row.StudentCode, (await db.Users.SingleAsync(x => x.Id == row.UserId)).Username);
        });
    }

    private async Task<Guid> ActivityAsync(DateTimeOffset start)
    {
        // Keep clear of the reserved Saturday window.
        while (start.ToOffset(TimeSpan.FromHours(7)).DayOfWeek == DayOfWeek.Saturday) start = start.AddDays(1);
        var activity = await Database.Use<ActivityService, ActivityDto>(x => x.CreateAsync(Database.AdminId,
            new("Khóa tài khoản DEMO " + Guid.NewGuid().ToString("N"), "TEST DEMO", "Khu A DEMO", start, start.AddHours(2), 2, 5,
                EnrollmentMode: EnrollmentMode.Mixed), default));
        await Database.Use<ActivityService, ActivityDto>(x => x.TransitionAsync(activity.Id, ActivityStatus.Open, default));
        return activity.Id;
    }

    private Task<int> ResetRequestsAsync(Guid studentId) =>
        Database.Use<LaborDbContext, int>(db => db.PasswordResets.CountAsync(x => x.StudentId == studentId));

    private async Task<(HttpStatusCode Status, string? Code, string? Token)> LoginAsync(string username, string password = Password)
    {
        using var response = await fixture.Client.PostAsJsonAsync("/api/auth/login", new { username, password });
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        return (response.StatusCode, body.TryGetProperty("code", out var code) ? code.GetString() : null,
            body.TryGetProperty("accessToken", out var token) ? token.GetString() : null);
    }

    private async Task<HttpResponseMessage> SendAsync(HttpMethod method, string path, string token, object? body = null)
    {
        using var request = new HttpRequestMessage(method, path) { Content = body is null ? null : JsonContent.Create(body) };
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return await fixture.Client.SendAsync(request);
    }
}
