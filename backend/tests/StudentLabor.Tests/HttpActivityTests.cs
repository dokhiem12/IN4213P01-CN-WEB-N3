using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using StudentLabor.Application.Features.Activities;
using StudentLabor.Application.Features.Identity;
using StudentLabor.Application.Features.Registrations;
using StudentLabor.Domain;
using StudentLabor.Infrastructure.Persistence;
using Xunit;

namespace StudentLabor.Tests;

[Trait("Category", "Postgres")]
public sealed class HttpActivityTests(ApiTestFixture fixture) : IClassFixture<ApiTestFixture>
{
    [Fact]
    public async Task NewActivityRequiresWholeSessionsIndependentOfDuration()
    {
        var startAt = fixture.Database.Clock.GetUtcNow().AddDays(1);
        var input = new { title = "Buổi lao động TEST DEMO", description = "DEMO", location = "DEMO",
            startAt, endAt = startAt.AddHours(2), creditSessions = 1.5, capacity = 2 };
        using var invalid = await Send(HttpMethod.Post, "admin/activities", input);
        Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);

        using var created = await Send(HttpMethod.Post, "admin/activities",
            new ActivityInput(input.title, input.description, input.location, startAt, input.endAt, 4, 2));
        Assert.Equal(HttpStatusCode.OK, created.StatusCode);
        var activity = Assert.IsType<ActivityDto>(await created.Content.ReadFromJsonAsync<ActivityDto>(
            new JsonSerializerOptions(JsonSerializerDefaults.Web) { Converters = { new System.Text.Json.Serialization.JsonStringEnumConverter() } }));
        Assert.Equal(4, activity.CreditSessions);
        Assert.Null(activity.CreditHours);
    }

    [Fact]
    public async Task AdminSetsSessionsOnCompletedLegacyActivityWithoutReplacingResults()
    {
        var student = await fixture.Database.CreateStudent();
        var absent = await fixture.Database.CreateStudent();
        var endAt = fixture.Database.Clock.GetUtcNow().AddDays(-1);
        var activity = new LaborActivity { Title = "Đợt cũ TEST DEMO", Description = "DEMO", Location = "DEMO",
            StartAt = endAt.AddHours(-2), EndAt = endAt, CreditHours = 1.5m, Capacity = 2,
            Status = ActivityStatus.Completed, CreatedBy = fixture.Database.AdminId };
        var result = new LaborRegistration { ActivityId = activity.Id, StudentId = student.Id, Status = RegistrationStatus.Completed };
        await fixture.Database.Use<LaborDbContext, int>(db =>
        {
            db.AddRange(activity, result,
                new LaborRegistration { ActivityId = activity.Id, StudentId = absent.Id, Status = RegistrationStatus.Absent },
                new LaborResult { RegistrationId = result.Id, RecognizedHours = 1.5m,
                    ConfirmedBy = fixture.Database.AdminId, ConfirmedAt = endAt });
            return db.SaveChangesAsync();
        });

        Task<LaborTotals> Totals(Guid userId) => fixture.Database.Use<RegistrationService, LaborTotals>(
            service => service.MyTotalsAsync(userId, default));
        Assert.Equal(new LaborTotals(1.5m, 1, 0), await Totals(student.UserId));
        var route = $"admin/activities/{activity.Id}/session-credit";
        using var forbidden = await Send(HttpMethod.Put, route, new { creditSessions = 3 }, "demo.student.a");
        Assert.Equal(HttpStatusCode.Forbidden, forbidden.StatusCode);
        using var applied = await Send(HttpMethod.Put, route, new { creditSessions = 3 });
        Assert.Equal(HttpStatusCode.OK, applied.StatusCode);
        using var retry = await Send(HttpMethod.Put, route, new { creditSessions = 3 });
        Assert.Equal(HttpStatusCode.OK, retry.StatusCode);
        using var conflicting = await Send(HttpMethod.Put, route, new { creditSessions = 4 });
        Assert.Equal(HttpStatusCode.Conflict, conflicting.StatusCode);

        var stored = await fixture.Database.Use<LaborDbContext, LaborResult>(db =>
            db.Results.SingleAsync(x => x.RegistrationId == result.Id));
        Assert.Equal(1.5m, stored.RecognizedHours);
        Assert.Equal(3, stored.RecognizedSessions);
        Assert.Equal(endAt, stored.ConfirmedAt);
        Assert.Equal(new LaborTotals(0, 1, 3), await Totals(student.UserId));
        Assert.Equal(new LaborTotals(0, 0, 0), await Totals(absent.UserId));
    }

    [Theory]
    [InlineData("title")]
    [InlineData("startAt")]
    [InlineData("endAt")]
    [InlineData("capacity")]
    [InlineData("creditSessions")]
    public async Task T05_InvalidUpdatePreservesActivity(string field)
    {
        var activity = await fixture.Database.CreateActivity();
        var input = PostgresTestDatabase.Input(activity);
        input = field switch
        {
            "title" => input with { Title = " " },
            "startAt" => input with { StartAt = fixture.Database.Clock.GetUtcNow() },
            "endAt" => input with { EndAt = input.StartAt },
            "capacity" => input with { Capacity = 0 },
            _ => input with { CreditSessions = 0 }
        };
        using var response = await Send(HttpMethod.Put, $"admin/activities/{activity.Id}", input);
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        using var problem = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.True(problem.RootElement.GetProperty("fieldErrors").TryGetProperty(field, out _));
        var saved = await fixture.Database.Use<ActivityService, ActivityDto>(service => service.GetAsync(activity.Id, false, default));
        Assert.Equal(activity, saved);
    }

    [Theory]
    [InlineData(ActivityStatus.Draft, "close")]
    [InlineData(ActivityStatus.Draft, "complete")]
    [InlineData(ActivityStatus.Open, "open")]
    [InlineData(ActivityStatus.Open, "complete")]
    [InlineData(ActivityStatus.Closed, "close")]
    [InlineData(ActivityStatus.Completed, "open")]
    [InlineData(ActivityStatus.Completed, "close")]
    [InlineData(ActivityStatus.Completed, "complete")]
    public async Task T06_InvalidTransitionsDoNotChangeStatus(ActivityStatus status, string action)
    {
        var start = fixture.Database.Clock.GetUtcNow().AddDays(2);
        var activity = await fixture.Database.Use<ActivityService, ActivityDto>(service => service.CreateAsync(fixture.Database.AdminId,
            new("HTTP STATE TEST DEMO", "DEMO", "DEMO", start, start.AddHours(2), 2, 1), default));
        if (status != ActivityStatus.Draft)
            await fixture.Database.Use<ActivityService, ActivityDto>(service => service.TransitionAsync(activity.Id, ActivityStatus.Open, default));
        if (status is ActivityStatus.Closed or ActivityStatus.Completed)
            await fixture.Database.Use<ActivityService, ActivityDto>(service => service.TransitionAsync(activity.Id, ActivityStatus.Closed, default));
        if (status == ActivityStatus.Completed)
        {
            fixture.Database.Clock.Now = activity.EndAt;
            await fixture.Database.Use<ActivityService, ActivityDto>(service => service.TransitionAsync(activity.Id, ActivityStatus.Completed, default));
        }
        using var response = await Send(HttpMethod.Post, $"admin/activities/{activity.Id}/{action}");
        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        using var problem = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.Equal("INVALID_ACTIVITY_TRANSITION", problem.RootElement.GetProperty("code").GetString());
        var saved = await fixture.Database.Use<ActivityService, ActivityDto>(service => service.GetAsync(activity.Id, false, default));
        Assert.Equal(status, saved.Status);
    }

    [Fact]
    public async Task T06_ReopenWorksBeforeStartAndIsRejectedAtStart()
    {
        var activity = await fixture.Database.CreateActivity();
        var student = await fixture.Database.CreateStudent();
        await fixture.Database.Use<RegistrationService, RegistrationDto>(service => service.RegisterAsync(student.UserId, activity.Id, default));
        await fixture.Database.Use<ActivityService, ActivityDto>(service => service.TransitionAsync(activity.Id, ActivityStatus.Closed, default));
        using var reopened = await Send(HttpMethod.Post, $"admin/activities/{activity.Id}/open");
        Assert.Equal(HttpStatusCode.OK, reopened.StatusCode);
        using var closed = await Send(HttpMethod.Post, $"admin/activities/{activity.Id}/close");
        Assert.Equal(HttpStatusCode.OK, closed.StatusCode);
        fixture.Database.Clock.Now = activity.StartAt;
        using var rejected = await Send(HttpMethod.Post, $"admin/activities/{activity.Id}/open");
        Assert.Equal(HttpStatusCode.Conflict, rejected.StatusCode);
        var saved = await fixture.Database.Use<ActivityService, ActivityDto>(service => service.GetAsync(activity.Id, false, default));
        Assert.Equal(ActivityStatus.Closed, saved.Status);
        Assert.Equal(1, saved.RegisteredCount);
    }

    [Theory]
    [InlineData("attendance")]
    [InlineData("confirm")]
    public async Task T02_T14_StudentCannotWriteAttendanceOrResults(string action)
    {
        var student = await fixture.Database.CreateStudent();
        var activity = await fixture.Database.CreateActivity();
        var registration = await fixture.Database.Use<RegistrationService, RegistrationDto>(service => service.RegisterAsync(student.UserId, activity.Id, default));
        using var response = await Send(action == "attendance" ? HttpMethod.Put : HttpMethod.Post,
            $"admin/activities/{activity.Id}/registrations/{registration.Id}/{action}", action == "attendance" ? new { status = "Present" } : null, "demo.student.a");
        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.Equal(0, await fixture.Database.Use<LaborDbContext, int>(db => db.Attendances.CountAsync(x => x.RegistrationId == registration.Id)));
        Assert.Equal(0, await fixture.Database.Use<LaborDbContext, int>(db => db.Results.CountAsync(x => x.RegistrationId == registration.Id)));
    }

    [Fact]
    public async Task T14_RegistrationFromAnotherActivityCannotBeMarked()
    {
        var student = await fixture.Database.CreateStudent();
        var activity = await fixture.Database.CreateActivity();
        var other = await fixture.Database.CreateActivity();
        var registration = await fixture.Database.Use<RegistrationService, RegistrationDto>(service => service.RegisterAsync(student.UserId, activity.Id, default));
        using var response = await Send(HttpMethod.Put, $"admin/activities/{other.Id}/registrations/{registration.Id}/attendance", new { status = "Present" });
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal(0, await fixture.Database.Use<LaborDbContext, int>(db => db.Attendances.CountAsync(x => x.RegistrationId == registration.Id)));
    }

    private async Task<HttpResponseMessage> Send(HttpMethod method, string path, object? body = null, string username = "demo.admin")
    {
        var login = await fixture.LoginAsync(username);
        using var request = new HttpRequestMessage(method, "/api/" + path) { Content = body is null ? null : JsonContent.Create(body) };
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", login.AccessToken);
        return await fixture.Client.SendAsync(request);
    }
}
