using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using StudentLabor.Application;
using StudentLabor.Application.Features.Activities;
using StudentLabor.Application.Features.Identity;
using StudentLabor.Domain;
using Xunit;

namespace StudentLabor.Tests;

[Trait("Category", "Postgres")]
public sealed class AccessAndActivityOrderingTests(ApiTestFixture fixture) : IClassFixture<ApiTestFixture>
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() }
    };

    [Fact]
    public async Task SessionCookiePersistsAcrossRequestsAndEnforcesCsrfAndLogout()
    {
        using var client = fixture.Factory.CreateClient(new WebApplicationFactoryClientOptions
        {
            HandleCookies = true
        });

        var login = await client.PostAsJsonAsync("/api/auth/login", new
        {
            username = "sinhvien1",
            password = fixture.Database.Configuration["Demo:Password"]
        });
        login.EnsureSuccessStatusCode();
        var setCookies = string.Join(";", login.Headers.GetValues("Set-Cookie"));
        Assert.Contains("sl_session=", setCookies);
        Assert.Contains("httponly", setCookies, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("sl_csrf=", setCookies);

        // Simulates F5 reload: cookie-only GET /api/auth/me without Authorization header.
        var me = await client.GetAsync("/api/auth/me");
        me.EnsureSuccessStatusCode();
        var account = await me.Content.ReadFromJsonAsync<AccountDto>(JsonOptions);
        Assert.Equal("sinhvien1", account!.Username);
        Assert.Equal(UserRole.Student, account.Role);

        // Cookie-authenticated state-changing request without X-CSRF-Token is rejected with 403.
        var csrfMissing = await client.PostAsync("/api/auth/logout", null);
        Assert.Equal(HttpStatusCode.Forbidden, csrfMissing.StatusCode);

        var csrfCookie = ExtractCookieValue(login.Headers.GetValues("Set-Cookie"), "sl_csrf");
        using var logout = new HttpRequestMessage(HttpMethod.Post, "/api/auth/logout");
        logout.Headers.Add("X-CSRF-Token", csrfCookie);
        var loggedOut = await client.SendAsync(logout);
        Assert.Equal(HttpStatusCode.NoContent, loggedOut.StatusCode);

        var afterLogout = await client.GetAsync("/api/auth/me");
        Assert.Equal(HttpStatusCode.Unauthorized, afterLogout.StatusCode);
    }

    [Fact]
    public async Task FortyAccountsCanLoginFromSingleIpWhileWrongAttemptsLockOnlyOneAccount()
    {
        var password = fixture.Database.Configuration["Demo:Password"]!;
        var usernames = new List<string>(40);
        for (var i = 1; i <= 40; i++)
        {
            var username = $"wifi.student.{i}.{Guid.NewGuid():N}"[..30];
            await fixture.Database.Use<IdentityService, StudentDto>(service => service.CreateAsync(
                new($"WIFI{i:D2}{Guid.NewGuid():N}"[..20], $"Sinh viên Wi-Fi {i}", "DEMO01", "CNTT (DEMO)", username, password),
                default));
            usernames.Add(username);
        }

        foreach (var username in usernames)
        {
            // Simulate each student loading the app (anonymous GET /api/auth/me) before logging in from the same Wi-Fi IP.
            var probe = await fixture.Client.GetAsync("/api/auth/me");
            Assert.Equal(HttpStatusCode.Unauthorized, probe.StatusCode);

            var response = await fixture.Client.PostAsJsonAsync("/api/auth/login", new { username, password });
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        }

        var lockedUser = usernames[0];
        for (var attempt = 0; attempt < 5; attempt++)
        {
            var bad = await fixture.Client.PostAsJsonAsync("/api/auth/login", new { username = lockedUser, password = "wrong-password-123" });
            Assert.Equal(HttpStatusCode.Unauthorized, bad.StatusCode);
        }
        var throttled = await fixture.Client.PostAsJsonAsync("/api/auth/login", new { username = lockedUser, password });
        Assert.Equal((HttpStatusCode)429, throttled.StatusCode);

        var otherUserOk = await fixture.Client.PostAsJsonAsync("/api/auth/login", new { username = usernames[1], password });
        Assert.Equal(HttpStatusCode.OK, otherUserOk.StatusCode);
    }

    [Fact]
    public async Task RateLimitIsIsolatedPerAuthenticatedUser()
    {
        await using var limitedFactory = fixture.Factory.WithWebHostBuilder(builder =>
            builder.ConfigureAppConfiguration((_, config) => config.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["RateLimiting:AuthenticatedPermitLimit"] = "3",
                ["RateLimiting:AnonymousPermitLimit"] = "100"
            })));
        using var client = limitedFactory.CreateClient();

        var studentA = await fixture.LoginAsync("sinhvien1");
        var studentB = await fixture.LoginAsync("demo.student.b");

        for (var i = 0; i < 3; i++)
        {
            using var req = new HttpRequestMessage(HttpMethod.Get, "/api/activities");
            req.Headers.Authorization = new("Bearer", studentA.AccessToken);
            Assert.Equal(HttpStatusCode.OK, (await client.SendAsync(req)).StatusCode);
        }

        using var overLimit = new HttpRequestMessage(HttpMethod.Get, "/api/activities");
        overLimit.Headers.Authorization = new("Bearer", studentA.AccessToken);
        var limitedResponse = await client.SendAsync(overLimit);
        Assert.Equal((HttpStatusCode)429, limitedResponse.StatusCode);

        using var logout = new HttpRequestMessage(HttpMethod.Post, "/api/auth/logout");
        logout.Headers.Authorization = new("Bearer", studentA.AccessToken);
        var ended = await client.SendAsync(logout);
        Assert.Equal(HttpStatusCode.NoContent, ended.StatusCode);
        Assert.Equal("", ExtractCookieValue(ended.Headers.GetValues("Set-Cookie"), "sl_session"));

        using var reqB = new HttpRequestMessage(HttpMethod.Get, "/api/activities");
        reqB.Headers.Authorization = new("Bearer", studentB.AccessToken);
        Assert.Equal(HttpStatusCode.OK, (await client.SendAsync(reqB)).StatusCode);
    }

    [Fact]
    public async Task StudentActivityListPrioritizesOpenWithSlotsBeforeFullAndClosedActivities()
    {
        var baseStart = fixture.Database.Clock.GetUtcNow().AddDays(20);
        while (LaborCalendar.OverlapsReservedTime(baseStart, baseStart.AddHours(2)))
            baseStart = baseStart.AddDays(1);

        var fullSoon = await fixture.Database.Use<ActivityService, ActivityDto>(s => s.CreateAsync(fixture.Database.AdminId,
            new("ORDER-FULL-SOON", "Đợt đầy", "DEMO", baseStart, baseStart.AddHours(2), 1, 1), default));
        await fixture.Database.Use<ActivityService, ActivityDto>(s => s.TransitionAsync(fullSoon.Id, ActivityStatus.Open, default));
        var filler = await fixture.Database.CreateStudent();
        await fixture.Database.Use<Application.Features.Registrations.RegistrationService, Application.Features.Registrations.RegistrationDto>(
            r => r.RegisterAsync(filler.UserId, fullSoon.Id, default));

        var openLater = await fixture.Database.Use<ActivityService, ActivityDto>(s => s.CreateAsync(fixture.Database.AdminId,
            new("ORDER-OPEN-LATER", "Đợt còn chỗ", "DEMO", baseStart.AddDays(3), baseStart.AddDays(3).AddHours(2), 2, 10), default));
        await fixture.Database.Use<ActivityService, ActivityDto>(s => s.TransitionAsync(openLater.Id, ActivityStatus.Open, default));

        var student = await fixture.LoginAsync("sinhvien1");
        using var req = new HttpRequestMessage(HttpMethod.Get, "/api/activities?search=ORDER-");
        req.Headers.Authorization = new("Bearer", student.AccessToken);
        var res = await fixture.Client.SendAsync(req);
        res.EnsureSuccessStatusCode();
        var page = (await res.Content.ReadFromJsonAsync<Page<ActivityDto>>(JsonOptions))!;

        Assert.Equal(["ORDER-OPEN-LATER", "ORDER-FULL-SOON"], page.Items.Select(x => x.Title).ToArray());

        using var available = new HttpRequestMessage(HttpMethod.Get, "/api/activities?search=ORDER-&availableOnly=true");
        available.Headers.Authorization = new("Bearer", student.AccessToken);
        var filtered = await fixture.Client.SendAsync(available);
        filtered.EnsureSuccessStatusCode();
        Assert.Equal(openLater.Id, Assert.Single((await filtered.Content.ReadFromJsonAsync<Page<ActivityDto>>(JsonOptions))!.Items).Id);

        using var restricted = new HttpRequestMessage(HttpMethod.Get, "/api/admin/dashboard/registrations");
        restricted.Headers.Authorization = new("Bearer", student.AccessToken);
        Assert.Equal(HttpStatusCode.Forbidden, (await fixture.Client.SendAsync(restricted)).StatusCode);
    }

    private static string ExtractCookieValue(IEnumerable<string> setCookieHeaders, string cookieName)
    {
        foreach (var header in setCookieHeaders)
        {
            var firstPart = header.Split(';', 2)[0];
            var prefix = cookieName + "=";
            if (firstPart.StartsWith(prefix, StringComparison.Ordinal))
                return firstPart.Substring(prefix.Length);
        }
        throw new InvalidOperationException($"Cookie '{cookieName}' not found.");
    }
}
