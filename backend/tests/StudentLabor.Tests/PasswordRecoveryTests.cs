using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.EntityFrameworkCore;
using StudentLabor.Application;
using StudentLabor.Application.Features.Identity;
using StudentLabor.Infrastructure.Persistence;
using Xunit;

namespace StudentLabor.Tests;

[Trait("Category", "Postgres")]
public sealed class PasswordRecoveryTests(ApiTestFixture fixture) : IClassFixture<ApiTestFixture>
{
    private const string Forgot = "/api/auth/forgot-password";
    private const string Reset = "/api/auth/reset-password";
    private const string Pending = "/api/admin/password-resets";
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() }
    };

    private async Task<HttpResponseMessage> Send(HttpMethod method, string path, string user = "admin", object? body = null)
    {
        var session = await fixture.LoginAsync(user);
        using var request = new HttpRequestMessage(method, path);
        request.Headers.Authorization = new("Bearer", session.AccessToken);
        if (body != null) request.Content = JsonContent.Create(body);
        return await fixture.Client.SendAsync(request);
    }

    private async Task<PasswordResetRow> Row(string code)
    {
        using var response = await Send(HttpMethod.Get, Pending);
        response.EnsureSuccessStatusCode();
        var json = await response.Content.ReadAsStringAsync();
        Assert.DoesNotContain("codeHash", json, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("passwordHash", json, StringComparison.OrdinalIgnoreCase);
        return (await response.Content.ReadFromJsonAsync<Page<PasswordResetRow>>())!.Items.Single(x => x.StudentCode == code);
    }

    [Fact]
    public async Task SignupAndApprovalAreClosedAndNoUnknownAccountCanBeCreated()
    {
        var before = await fixture.Database.Use<LaborDbContext, int>(db => db.Users.CountAsync());
        Assert.Equal(HttpStatusCode.NotFound, (await fixture.Client.PostAsJsonAsync("/api/auth/register",
            new { studentCode = "NONEXISTENT", password = "test-only-password" })).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await Send(HttpMethod.Get, "/api/admin/signups")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await Send(HttpMethod.Post, $"/api/admin/signups/{Guid.NewGuid()}/approve")).StatusCode);
        foreach (var studentCode in new[] { "NONEXISTENT", "admin" })
        {
            var response = await fixture.Client.PostAsJsonAsync(Forgot, new { studentCode });
            Assert.Equal(HttpStatusCode.Accepted, response.StatusCode);
            Assert.Empty(await response.Content.ReadAsStringAsync());
        }
        Assert.Equal(before, await fixture.Database.Use<LaborDbContext, int>(db => db.Users.CountAsync()));
        Assert.False(await fixture.Database.Use<LaborDbContext, bool>(db => db.PasswordResets.AnyAsync(
            x => db.Students.Any(s => s.Id == x.StudentId && (s.StudentCode == "ADMIN" || s.StudentCode == "NONEXISTENT")))));
    }

    [Fact]
    public async Task OnlyAdminCanIssueAndOneUseRevokesOldSessions()
    {
        const string username = "sinhvien1";
        const string password = "test-only-new-password";
        var input = new { studentCode = " demo001 " };
        var requests = await Task.WhenAll(fixture.Client.PostAsJsonAsync(Forgot, input), fixture.Client.PostAsJsonAsync(Forgot, input));
        Assert.All(requests, x => Assert.Equal(HttpStatusCode.Accepted, x.StatusCode));
        Assert.Equal(HttpStatusCode.Unauthorized, (await fixture.Client.GetAsync(Pending)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await Send(HttpMethod.Get, Pending, username)).StatusCode);
        var row = await Row("DEMO001");
        var issue = $"{Pending}/{row.Id}/issue";
        Assert.Equal(HttpStatusCode.Forbidden, (await Send(HttpMethod.Post, issue, username)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await Send(HttpMethod.Delete, $"{Pending}/{row.Id}", username)).StatusCode);
        var decisions = await Task.WhenAll(Send(HttpMethod.Post, issue), Send(HttpMethod.Post, issue));
        var issued = await Assert.Single(decisions, x => x.StatusCode == HttpStatusCode.OK).Content.ReadFromJsonAsync<IssuedCode>();
        Assert.Single(decisions, x => x.StatusCode == HttpStatusCode.Conflict);
        var savedHash = await fixture.Database.Use<LaborDbContext, string?>(db =>
            db.PasswordResets.Where(x => x.Id == row.Id).Select(x => x.CodeHash).SingleAsync());
        Assert.NotEqual(issued!.Code, savedHash);
        Assert.DoesNotContain(issued.Code, await (await Send(HttpMethod.Get, Pending)).Content.ReadAsStringAsync());
        Assert.Equal(HttpStatusCode.Accepted, (await fixture.Client.PostAsJsonAsync(Forgot, input)).StatusCode);
        var change = new ResetPasswordInput("DEMO001", issued.Code, password);
        Assert.Equal(HttpStatusCode.BadRequest, (await fixture.Client.PostAsJsonAsync(Reset,
            change with { StudentCode = "DEMO002" })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await fixture.Client.PostAsJsonAsync(Reset,
            change with { NewPassword = "short" })).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await Send(HttpMethod.Get, "/api/students/me", username)).StatusCode);
        var resets = await Task.WhenAll(fixture.Client.PostAsJsonAsync(Reset, change), fixture.Client.PostAsJsonAsync(Reset, change));
        Assert.Single(resets, x => x.StatusCode == HttpStatusCode.NoContent);
        Assert.Single(resets, x => x.StatusCode is HttpStatusCode.BadRequest or HttpStatusCode.Conflict);
        Assert.Equal(HttpStatusCode.BadRequest, (await fixture.Client.PostAsJsonAsync(Reset, change)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await Send(HttpMethod.Get, "/api/students/me", username)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await fixture.Client.PostAsJsonAsync("/api/auth/login",
            new { username, password = fixture.Database.Configuration["Demo:Password"] })).StatusCode);
        var login = await fixture.Client.PostAsJsonAsync("/api/auth/login", new { username, password });
        login.EnsureSuccessStatusCode();
        using var request = new HttpRequestMessage(HttpMethod.Get, "/api/students/me");
        request.Headers.Authorization = new("Bearer", (await login.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("accessToken").GetString());
        Assert.Equal(HttpStatusCode.OK, (await fixture.Client.SendAsync(request)).StatusCode);
    }

    [Fact]
    public async Task ExpiryAndCancellationInvalidateCodes()
    {
        var response = await fixture.Client.PostAsJsonAsync(Forgot, new { studentCode = "DEMO002" });
        Assert.Equal(HttpStatusCode.Accepted, response.StatusCode);
        var path = $"{Pending}/{(await Row("DEMO002")).Id}";
        var issued = (await (await Send(HttpMethod.Post, path + "/issue")).Content.ReadFromJsonAsync<IssuedCode>())!;
        fixture.Database.Clock.Now = issued.ExpiresAt;
        var input = new ResetPasswordInput("DEMO002", issued.Code, "test-only-new-password");
        Assert.Equal(HttpStatusCode.BadRequest, (await fixture.Client.PostAsJsonAsync(Reset, input)).StatusCode);
        var next = (await (await Send(HttpMethod.Post, path + "/issue")).Content.ReadFromJsonAsync<IssuedCode>())!;
        Assert.NotEqual(issued.Code, next.Code);
        Assert.Equal(HttpStatusCode.NoContent, (await Send(HttpMethod.Delete, path)).StatusCode);
        var error = await Assert.ThrowsAsync<AppException>(() => fixture.Database.Use<PasswordResetService, bool>(async service =>
        {
            await service.ResetAsync(input with { Code = next.Code }, default);
            return true;
        }));
        Assert.Equal("INVALID_RESET_CODE", error.Code);
    }

    [Fact]
    public async Task SchoolProfilePreservesOptionalDetailsWhenOmittedAndSupportsClearing()
    {
        var input = new StudentInput("TESTPROFILE", "Sinh viên DEMO", "TEST", "Khoa DEMO", "demo.profile",
            "test-only-password", "Ngành DEMO", "K24", "demo@example.edu", "+84 000 000 000");
        var invalid = await Send(HttpMethod.Post, "/api/admin/students", body: input with { Phone = "abc", SchoolEmail = "bad" });
        Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);
        var response = await Send(HttpMethod.Post, "/api/admin/students", body: input);
        response.EnsureSuccessStatusCode();
        var profile = (await response.Content.ReadFromJsonAsync<StudentDto>())!;
        Assert.Equal(input.Username, profile.Username);
        Assert.Equal(input.Major, profile.Major);
        Assert.NotNull(profile.CreatedAt);
        var path = "/api/admin/students/" + profile.Id;
        var update = new StudentUpdate(input.FullName, "TEST2", input.Faculty);
        var saved = await Send(HttpMethod.Put, path, body: update);
        saved.EnsureSuccessStatusCode();
        Assert.Equal(input.SchoolEmail, (await saved.Content.ReadFromJsonAsync<StudentDto>())!.SchoolEmail);
        var cleared = await Send(HttpMethod.Put, path, body: update with { Phone = "", Cohort = "K25" });
        cleared.EnsureSuccessStatusCode();
        var current = (await (await Send(HttpMethod.Get, path)).Content.ReadFromJsonAsync<StudentDto>())!;
        Assert.Null(current.Phone);
        Assert.Equal("K25", current.Cohort);
        Assert.Equal(HttpStatusCode.Forbidden, (await Send(HttpMethod.Get, path, "demo.student.b")).StatusCode);
    }

    [Fact]
    public async Task AuthenticatedUserCanChangePasswordAndOldSessionsAreRevoked()
    {
        const string username = "demo.changepass";
        const string initialPassword = "test-only-password";
        const string updatedPassword = "TestChanged1";
        var create = await Send(HttpMethod.Post, "/api/admin/students", body: new StudentInput(
            "DEMOCHANGEPASS", "Sinh viên Đổi MK", "TEST", "Khoa DEMO", username, initialPassword));
        create.EnsureSuccessStatusCode();

        Assert.Equal(HttpStatusCode.Unauthorized, (await fixture.Client.PostAsJsonAsync("/api/auth/change-password",
            new ChangePasswordInput(initialPassword, updatedPassword))).StatusCode);

        var loginResponse = await fixture.Client.PostAsJsonAsync("/api/auth/login",
            new { username, password = initialPassword });
        loginResponse.EnsureSuccessStatusCode();
        var oldSession = (await loginResponse.Content.ReadFromJsonAsync<LoginDto>(JsonOptions))!;
        using var wrongCurrent = new HttpRequestMessage(HttpMethod.Post, "/api/auth/change-password");
        wrongCurrent.Headers.Authorization = new("Bearer", oldSession.AccessToken);
        wrongCurrent.Content = JsonContent.Create(new ChangePasswordInput("wrong-password", updatedPassword));
        Assert.Equal(HttpStatusCode.BadRequest, (await fixture.Client.SendAsync(wrongCurrent)).StatusCode);

        using var change = new HttpRequestMessage(HttpMethod.Post, "/api/auth/change-password");
        change.Headers.Authorization = new("Bearer", oldSession.AccessToken);
        change.Content = JsonContent.Create(new ChangePasswordInput(initialPassword, updatedPassword));
        var changed = await fixture.Client.SendAsync(change);
        changed.EnsureSuccessStatusCode();
        var nextSession = (await changed.Content.ReadFromJsonAsync<LoginDto>(JsonOptions))!;

        using var staleRequest = new HttpRequestMessage(HttpMethod.Get, "/api/students/me");
        staleRequest.Headers.Authorization = new("Bearer", oldSession.AccessToken);
        Assert.Equal(HttpStatusCode.Unauthorized, (await fixture.Client.SendAsync(staleRequest)).StatusCode);

        using var freshRequest = new HttpRequestMessage(HttpMethod.Get, "/api/students/me");
        freshRequest.Headers.Authorization = new("Bearer", nextSession.AccessToken);
        Assert.Equal(HttpStatusCode.OK, (await fixture.Client.SendAsync(freshRequest)).StatusCode);

        Assert.Equal(HttpStatusCode.Unauthorized, (await fixture.Client.PostAsJsonAsync("/api/auth/login",
            new { username, password = initialPassword })).StatusCode);
        var relogin = await fixture.Client.PostAsJsonAsync("/api/auth/login",
            new { username, password = updatedPassword });
        relogin.EnsureSuccessStatusCode();
    }
}
