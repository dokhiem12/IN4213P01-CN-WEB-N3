using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using StudentLabor.Application.Features.Activities;
using StudentLabor.Application.Features.Identity;
using StudentLabor.Application.Features.Recommendations;
using StudentLabor.Application.Features.Registrations;
using StudentLabor.Domain;
using StudentLabor.Infrastructure.Persistence;
using Xunit;

namespace StudentLabor.Tests;

[Trait("Category", "Postgres")]
public sealed class RecommendationPostgresTests(ApiTestFixture fixture) : IClassFixture<ApiTestFixture>
{
    [Fact]
    public async Task SqlFiltersBeforeLimitAndHonorsOwnershipAndHalfOpenSchedule()
    {
        var database = fixture.Database;
        var owner = await database.CreateStudent();
        var other = await database.CreateStudent();
        var start = database.Clock.GetUtcNow().AddDays(20);
        var booked = await Create(start.AddHours(2), start.AddHours(4));
        await Register(owner.UserId, booked.Id);
        await Create(start.AddHours(3), start.AddHours(5)); // Overlaps owner's booked activity.
        var adjacent = await Create(start.AddHours(4), start.AddHours(5));
        var shared = await Create(start.AddHours(6), start.AddHours(7));
        await Register(other.UserId, shared.Id); // Other student's booking must not hide it.
        var full = await Create(start.AddHours(8), start.AddHours(9), capacity: 1);
        await Register(other.UserId, full.Id);
        await Create(start.AddHours(-1), start.AddHours(1)); // Only partly inside availability.
        await Create(start.AddHours(23), start.AddHours(25));
        var closed = await Create(start.AddHours(12), start.AddHours(13));
        await database.Use<ActivityService, ActivityDto>(service => service.TransitionAsync(closed.Id, ActivityStatus.Closed, default));
        for (var i = 0; i < 11; i++) await Create(start, start.AddHours(1), open: false);

        var rows = await database.Use<IRecommendationRepository, IReadOnlyList<ActivityDto>>(repo =>
            repo.CandidatesAsync(owner.Id, start, start.AddDays(1), database.Clock.GetUtcNow(), 10, default));
        Assert.Equal(new[] { adjacent.Id, shared.Id }, rows.Select(x => x.Id));
        var atStart = await database.Use<IRecommendationRepository, IReadOnlyList<ActivityDto>>(repo =>
            repo.CandidatesAsync(owner.Id, start, start.AddDays(1), adjacent.StartAt, 10, default));
        Assert.Equal(shared.Id, Assert.Single(atStart).Id);
        // Same eligibility as the registration use case, including schedule boundary equality.
        foreach (var row in rows)
        {
            var details = await database.Use<RegistrationService, ActivityDto>(service => service.GetDetailsAsync(owner.UserId, row.Id, default));
            Assert.Null(details.RegistrationBlockCode);
        }
    }

    [Fact]
    public async Task HttpReturnsValidatedAiRankingWithoutWritingRegistrationOrHours()
    {
        fixture.Database.Ai.Reset();
        var start = fixture.Database.Clock.GetUtcNow().AddDays(40);
        var activity = await Create(start, start.AddHours(2));
        var login = await fixture.LoginAsync("demo.student.b");
        fixture.Database.Ai.Replies.Enqueue(new(JsonSerializer.Serialize(new
        {
            recommendations = new[] { new { activityId = activity.Id, reason = RecommendationService.Reason(activity) } }
        }), []));
        var count = await fixture.Database.Registrations(activity.Id);
        using var response = await Send(login.AccessToken, new RecommendationInput(start, start.AddHours(2), "Công việc DEMO"));
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var data = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.Equal("Ai", data.RootElement.GetProperty("mode").GetString());
        var row = Assert.Single(data.RootElement.GetProperty("recommendations").EnumerateArray());
        Assert.Equal(activity.Id, row.GetProperty("activity").GetProperty("id").GetGuid());
        Assert.Equal(count, await fixture.Database.Registrations(activity.Id));
        Assert.Equal(0, await fixture.Database.Use<LaborDbContext, int>(db => db.Set<PendingAction>().CountAsync()));
        Assert.Equal(0, (await fixture.Database.Use<IdentityService, StudentDto>(service => service.MyProfileAsync(login.Account.Id, default))).TotalRecognizedSessions);
    }

    [Fact]
    public async Task HttpRejectsClientSuppliedIdentityAndPreservesFieldErrors()
    {
        var login = await fixture.LoginAsync("demo.student.a");
        var start = fixture.Database.Clock.GetUtcNow().AddDays(3);
        using var spoofed = await Send(login.AccessToken, new { availableFrom = start, availableTo = start.AddHours(1), userId = Guid.NewGuid() });
        Assert.Equal(HttpStatusCode.BadRequest, spoofed.StatusCode);
        using var invalid = await Send(login.AccessToken, new RecommendationInput(start, start, "DEMO"));
        Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);
        using var problem = JsonDocument.Parse(await invalid.Content.ReadAsStringAsync());
        Assert.True(problem.RootElement.GetProperty("fieldErrors").TryGetProperty("availableTo", out _));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task HttpRequiresStudentRole(bool admin)
    {
        var token = admin ? (await fixture.LoginAsync()).AccessToken : null;
        var start = fixture.Database.Clock.GetUtcNow().AddDays(3);
        using var response = await Send(token, new RecommendationInput(start, start.AddHours(1)));
        Assert.Equal(admin ? HttpStatusCode.Forbidden : HttpStatusCode.Unauthorized, response.StatusCode);
    }

    private async Task<ActivityDto> Create(DateTimeOffset start, DateTimeOffset end, int capacity = 2, bool open = true)
    {
        var activity = await fixture.Database.Use<ActivityService, ActivityDto>(service => service.CreateAsync(fixture.Database.AdminId,
            new("RECOMMEND TEST DEMO " + Guid.NewGuid().ToString("N"), "Công việc DEMO", "Địa điểm DEMO", start, end, 1, capacity), default));
        return open ? await fixture.Database.Use<ActivityService, ActivityDto>(service => service.TransitionAsync(activity.Id, ActivityStatus.Open, default)) : activity;
    }
    private Task<RegistrationDto> Register(Guid user, Guid activity) => fixture.Database.Use<RegistrationService, RegistrationDto>(service => service.RegisterAsync(user, activity, default));
    private Task<HttpResponseMessage> Send(string? token, object input)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, "/api/ai/recommendations") { Content = JsonContent.Create(input) };
        if (token is not null) request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return fixture.Client.SendAsync(request);
    }
}
