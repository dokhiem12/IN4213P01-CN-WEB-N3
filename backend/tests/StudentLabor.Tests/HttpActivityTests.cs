using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using StudentLabor.Application.Features.Activities;
using StudentLabor.Application.Features.Registrations;
using StudentLabor.Domain;
using StudentLabor.Infrastructure.Persistence;
using Xunit;

namespace StudentLabor.Tests;

[Trait("Category", "Postgres")]
public sealed class HttpActivityTests(ApiTestFixture fixture) : IClassFixture<ApiTestFixture>
{
    [Theory]
    [InlineData("title")]
    [InlineData("startAt")]
    [InlineData("endAt")]
    [InlineData("capacity")]
    [InlineData("creditHours")]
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
            _ => input with { CreditHours = 100 }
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
