using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Options;
using StudentLabor.Domain;
using StudentLabor.Infrastructure.Authentication;
using Xunit;

namespace StudentLabor.Tests;

[Trait("Category", "Postgres")]
public sealed class SessionRenewalHttpTests(ApiTestFixture fixture) : IClassFixture<ApiTestFixture>
{
    private const string Csrf = "test-csrf-value";

    [Fact]
    public async Task WorkingUserKeepsTheSessionAndTheSameCsrfValue()
    {
        var response = await SendAsync("/api/auth/me", cookie: await TokenAsync("sinhvien1", ageMinutes: 20));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var renewed = CookieValue(response, "sl_session");
        Assert.NotNull(renewed);
        Assert.Equal(Csrf, CookieValue(response, "sl_csrf"));
        Assert.False(response.Headers.Contains("X-Renewed-Token"));
        Assert.Equal(HttpStatusCode.OK, (await SendAsync("/api/auth/me", cookie: renewed)).StatusCode);
    }

    [Fact]
    public async Task FreshSessionPollingAndLogoutDoNotRenew()
    {
        Assert.Null(CookieValue(await SendAsync("/api/auth/me", cookie: await TokenAsync("sinhvien1", 5)), "sl_session"));

        var aging = await TokenAsync("sinhvien1", 20);
        var poll = await SendAsync("/api/notifications/unread-count", cookie: aging);
        Assert.Equal(HttpStatusCode.OK, poll.StatusCode);
        Assert.Null(CookieValue(poll, "sl_session"));

        var logout = await SendAsync("/api/auth/logout", HttpMethod.Post, cookie: aging);
        Assert.Equal(HttpStatusCode.NoContent, logout.StatusCode);
        Assert.Equal("", CookieValue(logout, "sl_session"));

        Assert.Equal(HttpStatusCode.Unauthorized,
            (await SendAsync("/api/auth/me", cookie: await TokenAsync("sinhvien1", 31))).StatusCode);
    }

    [Fact]
    public async Task HeaderSessionGetsTheTokenBackAndLeavesAnotherAccountsCookieAlone()
    {
        var student = await TokenAsync("sinhvien1", 20);
        var admin = await TokenAsync("admin", 20);

        var sameUser = await SendAsync("/api/auth/me", bearer: student, cookie: student);
        Assert.Single(sameUser.Headers.GetValues("X-Renewed-Token"));
        Assert.NotNull(CookieValue(sameUser, "sl_session"));

        var otherTab = await SendAsync("/api/auth/me", bearer: student, cookie: admin);
        Assert.Single(otherTab.Headers.GetValues("X-Renewed-Token"));
        Assert.Null(CookieValue(otherTab, "sl_session"));
    }

    [Fact]
    public async Task RevokedSessionIsNotRenewed()
    {
        var response = await SendAsync("/api/auth/me", cookie: await TokenAsync("sinhvien1", 20, versionOffset: 1));
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Null(CookieValue(response, "sl_session"));
    }

    [Theory]
    [InlineData("/api/admin/students?search=%00")]
    [InlineData("/api/admin/activities?search=a%00b")]
    [InlineData("/api/admin/audit-logs?Category=%00")]
    [InlineData("/api/admin/reports/labor?faculty=%00")]
    public async Task NulCharacterInTheAddressIsInvalidInput(string path) =>
        await AssertInvalidAsync(await SendAsync(path, bearer: await TokenAsync("admin", 0)));

    [Fact]
    public async Task NulCharacterInTheBodyIsInvalidInput()
    {
        var content = new StringContent("{\"name\":\"Khoa\\u0000DEMO\"}", Encoding.UTF8, "application/json");
        await AssertInvalidAsync(await SendAsync("/api/admin/catalog/faculties", HttpMethod.Post,
            bearer: await TokenAsync("admin", 0), content: content));
    }

    private static async Task AssertInvalidAsync(HttpResponseMessage response)
    {
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("VALIDATION_ERROR", body.GetProperty("code").GetString());
    }

    [Fact]
    public async Task SixthFailedLoginReturns429WithRetryAfterHeaderAndJsonSeconds()
    {
        var username = "lockout.demo." + Guid.NewGuid().ToString("N")[..8];
        for (var i = 0; i < 5; i++)
        {
            using var attempt = await fixture.Client.PostAsJsonAsync("/api/auth/login",
                new { username, password = "wrong-password-123" });
            Assert.Equal(HttpStatusCode.Unauthorized, attempt.StatusCode);
        }

        using var blocked = await fixture.Client.PostAsJsonAsync("/api/auth/login",
            new { username, password = "wrong-password-123" });
        Assert.Equal(HttpStatusCode.TooManyRequests, blocked.StatusCode);
        Assert.True(blocked.Headers.TryGetValues("Retry-After", out var retryHeaders));
        Assert.True(int.TryParse(retryHeaders.Single(), out var headerSeconds) && headerSeconds > 0);

        var body = await blocked.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("TOO_MANY_LOGIN_ATTEMPTS", body.GetProperty("code").GetString());
        Assert.True(body.GetProperty("retryAfterSeconds").GetInt32() > 0);
    }

    // A real token signed by the fixture's key, as if the user had logged in some minutes ago.
    private async Task<string> TokenAsync(string username, int ageMinutes, int versionOffset = 0)
    {
        var account = (await fixture.LoginAsync(username)).Account;
        var configuration = fixture.Database.Configuration;
        var issuer = new TokenIssuer(Options.Create(new JwtOptions
        {
            SigningKey = configuration["Jwt:SigningKey"]!,
            Issuer = configuration["Jwt:Issuer"]!,
            Audience = configuration["Jwt:Audience"]!
        }), new ControlledClock { Now = DateTimeOffset.UtcNow.AddMinutes(-ageMinutes) });
        return issuer.Issue(new UserAccount
        {
            Id = account.Id, Username = account.Username, Role = account.Role, PasswordHash = "",
            SessionVersion = versionOffset
        }).AccessToken;
    }

    private async Task<HttpResponseMessage> SendAsync(string path, HttpMethod? method = null,
        string? cookie = null, string? bearer = null, HttpContent? content = null)
    {
        using var request = new HttpRequestMessage(method ?? HttpMethod.Get, path) { Content = content };
        if (cookie is not null)
        {
            request.Headers.Add("Cookie", $"sl_session={cookie}; sl_csrf={Csrf}");
            request.Headers.Add("X-CSRF-Token", Csrf);
        }
        if (bearer is not null) request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", bearer);
        return await fixture.Client.SendAsync(request);
    }

    private static string? CookieValue(HttpResponseMessage response, string name) =>
        !response.Headers.TryGetValues("Set-Cookie", out var cookies) ? null : cookies
            .Where(x => x.StartsWith(name + "=", StringComparison.Ordinal))
            .Select(x => x[(name.Length + 1)..].Split(';')[0]).LastOrDefault();
}
