using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using StudentLabor.Application.Features.AI;
using StudentLabor.Infrastructure.AI;
using StudentLabor.Infrastructure.Persistence;
using Xunit;

namespace StudentLabor.Tests;

[Trait("Category", "Postgres")]
public sealed class AiUsageReportPostgresTests(ApiTestFixture fixture) : IClassFixture<ApiTestFixture>
{
    [Fact]
    public async Task SqlAggregationHonorsDayBoundariesStatusesCoverageAndLargeTokenSums()
    {
        var from = new DateTimeOffset(2030, 1, 14, 17, 0, 0, TimeSpan.Zero); // Jan 15 Vietnam.
        var to = from.AddDays(1);
        var requestId = Guid.NewGuid(); // Multiple provider operations can share one logical request.
        await Add(
            Row(from.AddTicks(-1), "chat", "test-chat", "ok", 999, 999),
            Row(from, "chat", "test-chat", "ok", int.MaxValue, 10, requestId),
            Row(from.AddHours(1), "chat", "test-chat", "ok", int.MaxValue, null),
            Row(from.AddHours(2), "chat", "test-chat", "quota_exhausted"),
            Row(from.AddHours(3), "chat", "test-chat", "cancelled"),
            Row(from.AddHours(4), "chat", "second-model", "ok", 0, 0),
            Row(from.AddHours(5), "embedding", "test-embedding", "ok", 40, null, requestId),
            Row(from.AddHours(6), "moderation", "test-moderation", "ok", requestId: requestId),
            Row(to.AddTicks(-1), "moderation", "test-moderation", "http_429"),
            Row(to, "chat", "test-chat", "ok", 999, 999));
        var report = await fixture.Database.Use<AiUsageReportService, AiUsageReport>(service => service.GetAsync(new(2030, 1, 15), new(2030, 1, 15), default));
        Assert.Equal(8, report.Totals.RequestCount);
        Assert.Equal(5, report.Totals.SuccessfulRequests);
        Assert.Equal(3, report.Totals.FailedRequests);
        Assert.Equal(4294967334L, report.Totals.InputTokens);
        Assert.Equal(10, report.Totals.OutputTokens);
        Assert.Equal(4, report.Totals.InputReportedRequests);
        Assert.Equal(2, report.Totals.OutputReportedRequests);
        Assert.Equal(4, report.Groups.Count);
        var chat = Assert.Single(report.Groups, x => x.Model == "test-chat");
        Assert.Equal(4, chat.Metrics.RequestCount);
        Assert.Equal(2, chat.Metrics.InputReportedRequests);
        var moderation = Assert.Single(report.Groups, x => x.Operation == "moderation");
        Assert.Null(moderation.Metrics.InputTokens);
        Assert.Null(moderation.Metrics.OutputTokens);
        Assert.Equal(0, moderation.Metrics.InputReportedRequests);
        Assert.Equal(0, Assert.Single(report.Groups, x => x.Model == "second-model").Metrics.InputTokens);
    }

    [Fact]
    public async Task AdminHttpReportIsReadOnlyAndDoesNotCallProviderOrReturnTechnicalLogFields()
    {
        fixture.Database.Ai.Reset();
        var at = new DateTimeOffset(2030, 2, 1, 0, 0, 0, TimeSpan.Zero);
        await Add(Row(at, "chat", "HTTP REPORT TEST DEMO", "ok", 23, 5));
        var before = await fixture.Database.Use<LaborDbContext, int>(db => db.Set<AiUsage>().CountAsync());
        var token = (await fixture.LoginAsync()).AccessToken;
        using var response = await Send(token, "?from=2030-02-01&to=2030-02-01");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var root = body.RootElement;
        Assert.Equal("2030-02-01", root.GetProperty("from").GetString());
        Assert.Equal(1, root.GetProperty("totals").GetProperty("requestCount").GetInt64());
        Assert.Equal(23, root.GetProperty("totals").GetProperty("inputTokens").GetInt64());
        Assert.Equal(new[] { "from", "to", "observedAt", "totals", "groups" }, root.EnumerateObject().Select(x => x.Name));
        var row = Assert.Single(root.GetProperty("groups").EnumerateArray());
        Assert.Equal(new[] { "operation", "model", "metrics" }, row.EnumerateObject().Select(x => x.Name));
        Assert.Equal(before, await fixture.Database.Use<LaborDbContext, int>(db => db.Set<AiUsage>().CountAsync()));
        Assert.Equal(0, fixture.Database.Ai.ChatCalls);
        Assert.Equal(0, fixture.Database.Ai.ModerationCalls);
    }

    [Fact]
    public async Task EmptyHttpReportReturnsZeroRequestsAndNullableTokens()
    {
        using var response = await Send((await fixture.LoginAsync()).AccessToken, "?from=2030-03-01&to=2030-03-01");
        response.EnsureSuccessStatusCode();
        using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.Equal(0, body.RootElement.GetProperty("totals").GetProperty("requestCount").GetInt64());
        Assert.Equal(JsonValueKind.Null, body.RootElement.GetProperty("totals").GetProperty("inputTokens").ValueKind);
        Assert.Equal(JsonValueKind.Null, body.RootElement.GetProperty("totals").GetProperty("outputTokens").ValueKind);
        Assert.Equal(0, body.RootElement.GetProperty("groups").GetArrayLength());
    }

    [Fact]
    public async Task StoredReportRemainsAvailableWithoutConfiguredAiKeys()
    {
        await using var factory = fixture.Factory.WithWebHostBuilder(builder => builder.ConfigureServices(services =>
            services.PostConfigure<OpenAiOptions>(options =>
            { options.ApiKey = ""; options.EmbeddingApiKey = ""; options.ModerationApiKey = ""; })));
        using var client = factory.CreateClient();
        Assert.False(factory.Services.GetRequiredService<AiSettings>().Configured);
        var login = await client.PostAsJsonAsync("/api/auth/login", new { username = "demo.admin", password = fixture.Database.Configuration["Demo:Password"] });
        login.EnsureSuccessStatusCode();
        using var token = JsonDocument.Parse(await login.Content.ReadAsStringAsync());
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token.RootElement.GetProperty("accessToken").GetString());
        using var response = await client.GetAsync("/api/admin/ai/usage?from=2030-04-01&to=2030-04-01");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Theory]
    [InlineData("?from=2030-02-02&to=2030-02-01")]
    [InlineData("?from=2030-01-01&to=2031-01-02")]
    [InlineData("?to=0001-01-01")]
    [InlineData("?from=invalid-date")]
    public async Task HttpRejectsInvalidDatesWithValidationErrors(string query)
    {
        using var response = await Send((await fixture.LoginAsync()).AccessToken, query);
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.Equal("VALIDATION_ERROR", body.RootElement.GetProperty("code").GetString());
        Assert.NotEmpty(body.RootElement.GetProperty("fieldErrors").EnumerateObject());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task HttpReportRequiresAdmin(bool student)
    {
        var token = student ? (await fixture.LoginAsync("demo.student.a")).AccessToken : null;
        using var response = await Send(token);
        Assert.Equal(student ? HttpStatusCode.Forbidden : HttpStatusCode.Unauthorized, response.StatusCode);
    }

    private async Task Add(params AiUsage[] entries) => await fixture.Database.Use<LaborDbContext, int>(async db =>
    { db.AddRange(entries); return await db.SaveChangesAsync(); });

    private static AiUsage Row(DateTimeOffset at, string operation, string model, string status,
        int? input = null, int? output = null, Guid? requestId = null) => new()
    {
        RequestId = requestId ?? Guid.NewGuid(), Operation = operation, Model = model, Status = status,
        InputTokens = input, OutputTokens = output, LatencyMs = 100, CreatedAt = at
    };

    private Task<HttpResponseMessage> Send(string? token, string query = "")
    {
        var request = new HttpRequestMessage(HttpMethod.Get, "/api/admin/ai/usage" + query);
        if (token is not null) request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return fixture.Client.SendAsync(request);
    }
}
