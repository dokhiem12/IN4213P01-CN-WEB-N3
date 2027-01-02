using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection;
using StudentLabor.Application.Features.AI;
using StudentLabor.Infrastructure.AI;
using Xunit;

namespace StudentLabor.Tests;

[Trait("Category", "Postgres")]
public sealed class EmptyDashboardTests
{
    [Fact]
    public async Task T31_EmptyDatabaseAndNewStudentReturnZeroThenRealUpdatedCounts()
    {
        var database = new PostgresTestDatabase { SeedDemoData = false };
        await database.InitializeAsync();
        try
        {
            await using var factory = new ApiTestFactory(database);
            using var client = factory.CreateClient();
            await HttpAcceptance.Login(client, "admin", database.Configuration["Demo:Password"]!);
            var admin = await client.GetFromJsonAsync<JsonElement>("/api/admin/dashboard");
            foreach (var field in new[] { "studentCount", "activityCount", "registrationCount", "completedCount" })
                Assert.Equal(0, admin.GetProperty(field).GetInt32());
            Assert.Equal(0, admin.GetProperty("recentActivities").GetArrayLength());
            Assert.Equal(0, admin.GetProperty("phaseCounts").GetProperty("open").GetInt32());
            using var created = await client.PostAsJsonAsync("/api/admin/students", new
            { studentCode = "EMPTY-DEMO", fullName = "Empty TEST DEMO", className = "DEMO01", faculty = "DEMO", username = "empty.demo", initialPassword = "Generated-test-password" });
            created.EnsureSuccessStatusCode();
            // Create 8 open activities and verify system-wide phaseCounts.open == 8 while recentActivities stays capped at 6.
            for (var i = 0; i < 8; i++)
            {
                var start = database.Clock.GetUtcNow().AddDays(3 + i);
                while (StudentLabor.Domain.LaborCalendar.OverlapsReservedTime(start, start.AddHours(2))) start = start.AddDays(1);
                var act = await database.Use<StudentLabor.Application.Features.Activities.ActivityService, StudentLabor.Application.Features.Activities.ActivityDto>(
                    s => s.CreateAsync(database.AdminId, new("Đợt Dashboard " + i, "Mô tả", "Khu A", start, start.AddHours(2), 1, 10), default));
                await database.Use<StudentLabor.Application.Features.Activities.ActivityService, StudentLabor.Application.Features.Activities.ActivityDto>(
                    s => s.TransitionAsync(act.Id, StudentLabor.Domain.ActivityStatus.Open, default));
            }
            var changed = await client.GetFromJsonAsync<JsonElement>("/api/admin/dashboard");
            Assert.Equal(1, changed.GetProperty("studentCount").GetInt32());
            Assert.Equal(8, changed.GetProperty("activityCount").GetInt32());
            Assert.Equal(6, changed.GetProperty("recentActivities").GetArrayLength());
            Assert.Equal(8, changed.GetProperty("phaseCounts").GetProperty("open").GetInt32());
            await HttpAcceptance.Login(client, "empty.demo", "Generated-test-password");
            var dashboard = await client.GetFromJsonAsync<JsonElement>("/api/students/me/dashboard");
            foreach (var field in new[] { "totalRecognizedSessions", "completedCount", "registrationCount", "upcomingCount" })
                Assert.Equal(0, dashboard.GetProperty(field).GetDecimal());
            Assert.Equal(0, dashboard.GetProperty("upcoming").GetArrayLength());
            var history = await client.GetFromJsonAsync<JsonElement>("/api/students/me/registrations");
            Assert.Equal(0, history.GetProperty("items").GetArrayLength());
        }
        finally { await database.DisposeAsync(); }
    }
}

[Trait("Category", "Postgres")]
public sealed class MissingAiConfigurationTests
{
    [Fact]
    public async Task T36_MissingProviderKeysDoesNotPreventNormalRegistration()
    {
        var database = new PostgresTestDatabase();
        await database.InitializeAsync();
        try
        {
            await using var factory = new ApiTestFactory(database, useRealAi: true).WithWebHostBuilder(builder =>
                builder.ConfigureServices(services => services.PostConfigure<OpenAiOptions>(options =>
                { options.ApiKey = ""; options.EmbeddingApiKey = ""; options.ModerationApiKey = ""; })));
            using var client = factory.CreateClient();
            using (var scope = factory.Services.CreateScope())
            {
                Assert.IsType<OpenAiAdapter>(scope.ServiceProvider.GetRequiredService<IAiProvider>());
                Assert.False(scope.ServiceProvider.GetRequiredService<AiSettings>().Configured);
            }
            await HttpAcceptance.Login(client, "demo.student.b", database.Configuration["Demo:Password"]!);
            var status = await client.GetFromJsonAsync<JsonElement>("/api/ai/status");
            Assert.False(status.GetProperty("configured").GetBoolean());
            using var conversationResponse = await client.PostAsync("/api/ai/conversations", null);
            conversationResponse.EnsureSuccessStatusCode();
            var conversation = await conversationResponse.Content.ReadFromJsonAsync<JsonElement>();
            using var failed = await client.PostAsJsonAsync($"/api/ai/conversations/{conversation.GetProperty("id").GetGuid()}/messages", new { message = "UNIT DEMO" });
            Assert.Equal(HttpStatusCode.ServiceUnavailable, failed.StatusCode);
            var problem = await failed.Content.ReadFromJsonAsync<JsonElement>();
            Assert.Equal("AI_NOT_CONFIGURED", problem.GetProperty("code").GetString());
            Assert.True(!problem.GetRawText().Contains(database.Configuration["Jwt:SigningKey"]!, StringComparison.Ordinal), "Secret detected in API response.");
            var activity = await database.CreateActivity();
            using var registration = await client.PostAsync($"/api/activities/{activity.Id}/registrations", null);
            registration.EnsureSuccessStatusCode();
            Assert.Equal(1, await database.Registrations(activity.Id));
        }
        finally { await database.DisposeAsync(); }
    }
}

[Trait("Category", "Postgres")]
public sealed class LoginRateLimitTests(ApiTestFixture fixture) : IClassFixture<ApiTestFixture>
{
    [Fact]
    public async Task T29_LoginLimitRejectsExcessiveFailuresPerAccount()
    {
        for (var index = 0; index < 6; index++)
        {
            using var response = await fixture.Client.PostAsJsonAsync("/api/auth/login", new { username = "nonexistent.demo", password = "Wrong-test-password" });
            Assert.Equal(index < 5 ? HttpStatusCode.Unauthorized : HttpStatusCode.TooManyRequests, response.StatusCode);
        }
    }
}

[Trait("Category", "Postgres")]
public sealed class ChatRateLimitTests(ApiTestFixture fixture) : IClassFixture<ApiTestFixture>
{
    [Fact]
    public async Task T29_ChatLimitIsPerStudentAndDoesNotBlockAnotherStudent()
    {
        async Task<Guid> Conversation(string username)
        {
            var login = await fixture.LoginAsync(username);
            fixture.Client.DefaultRequestHeaders.Authorization = new("Bearer", login.AccessToken);
            using var response = await fixture.Client.PostAsync("/api/ai/conversations", null);
            response.EnsureSuccessStatusCode();
            return (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();
        }
        var first = await Conversation("sinhvien1");
        for (var index = 0; index < 13; index++)
        {
            using var response = await fixture.Client.PostAsJsonAsync($"/api/ai/conversations/{first}/messages", new { message = "DEMO " + index });
            Assert.Equal(index < 12 ? HttpStatusCode.OK : HttpStatusCode.TooManyRequests, response.StatusCode);
        }
        var second = await Conversation("demo.student.b");
        using var allowed = await fixture.Client.PostAsJsonAsync($"/api/ai/conversations/{second}/messages", new { message = "DEMO" });
        Assert.Equal(HttpStatusCode.OK, allowed.StatusCode);
    }
}

internal static class HttpAcceptance
{
    public static async Task Login(HttpClient client, string username, string password)
    {
        client.DefaultRequestHeaders.Authorization = null;
        using var response = await client.PostAsJsonAsync("/api/auth/login", new { username, password });
        response.EnsureSuccessStatusCode();
        var session = await response.Content.ReadFromJsonAsync<JsonElement>();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", session.GetProperty("accessToken").GetString());
    }
}

[Trait("Category", "Postgres")]
public sealed class GlobalRateLimitTests(ApiTestFixture fixture) : IClassFixture<ApiTestFixture>
{
    [Fact]
    public async Task T29_GlobalLimitRejectsAnonymousRequestsOverIpQuota()
    {
        for (var index = 0; index < 301; index++)
        {
            var protectedRoute = index % 2 == 1;
            using var response = await fixture.Client.GetAsync(protectedRoute ? "/api/admin/students" : "/health");
            Assert.Equal(index >= 300 ? HttpStatusCode.TooManyRequests : protectedRoute ? HttpStatusCode.Unauthorized : HttpStatusCode.OK, response.StatusCode);
        }
    }
}
