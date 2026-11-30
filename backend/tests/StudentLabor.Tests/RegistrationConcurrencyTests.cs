using StudentLabor.Application;
using StudentLabor.Application.Features.Activities;
using StudentLabor.Application.Features.Registrations;
using StudentLabor.Domain;
using Xunit;

namespace StudentLabor.Tests;

[Trait("Category", "Postgres")]
public sealed class RegistrationConcurrencyTests(PostgresTestDatabase database) : IClassFixture<PostgresTestDatabase>
{
    [Fact]
    public async Task T13_ClosingAndRegistrationHaveAConsistentSerialOutcome()
    {
        var student = await database.CreateStudent();
        var activity = await database.CreateActivity();
        var registration = TryRegister(student.UserId, activity.Id);
        var close = database.Use<ActivityService, ActivityDto>(service => service.TransitionAsync(activity.Id, ActivityStatus.Closed, default));
        await Task.WhenAll(registration, close);
        var registrationCode = await registration;
        var saved = await database.Use<ActivityService, ActivityDto>(service => service.GetAsync(activity.Id, false, default));
        Assert.Equal(ActivityStatus.Closed, saved.Status);
        Assert.Equal(registrationCode is null ? 1 : 0, saved.RegisteredCount);
        Assert.True(saved.RegisteredCount <= saved.Capacity);
        if (registrationCode is not null) Assert.Equal("REGISTRATION_CLOSED", registrationCode);
    }

    [Fact]
    public async Task T13_ReducingCapacityAndLastSlotRegistrationStayConsistent()
    {
        var first = await database.CreateStudent();
        var second = await database.CreateStudent();
        var activity = await database.CreateActivity(2);
        await database.Use<RegistrationService, RegistrationDto>(service => service.RegisterAsync(first.UserId, activity.Id, default));
        var registration = TryRegister(second.UserId, activity.Id);
        var update = TryUpdate(activity, PostgresTestDatabase.Input(activity) with { Capacity = 1 });
        await Task.WhenAll(registration, update);
        var registrationCode = await registration;
        var updateCode = await update;
        var saved = await database.Use<ActivityService, ActivityDto>(service => service.GetAsync(activity.Id, false, default));
        Assert.True(saved.RegisteredCount <= saved.Capacity);
        if (registrationCode is null)
        {
            Assert.Equal(2, saved.RegisteredCount);
            Assert.Equal(2, saved.Capacity);
            Assert.Equal("CAPACITY_TOO_LOW", updateCode);
        }
        else
        {
            Assert.Equal("ACTIVITY_FULL", registrationCode);
            Assert.Null(updateCode);
            Assert.Equal(1, saved.RegisteredCount);
            Assert.Equal(1, saved.Capacity);
        }
    }

    [Theory]
    [InlineData("schedule", "ACTIVITY_SCHEDULE_LOCKED")]
    [InlineData("credit", "ACTIVITY_SCHEDULE_LOCKED")]
    [InlineData("capacity", "CAPACITY_TOO_LOW")]
    public async Task T07_RegisteredActivityProtectsPublishedTerms(string change, string expectedCode)
    {
        var first = await database.CreateStudent();
        var second = await database.CreateStudent();
        var activity = await database.CreateActivity(2);
        await database.Use<RegistrationService, RegistrationDto>(service => service.RegisterAsync(first.UserId, activity.Id, default));
        await database.Use<RegistrationService, RegistrationDto>(service => service.RegisterAsync(second.UserId, activity.Id, default));
        var input = PostgresTestDatabase.Input(activity);
        input = change switch
        {
            "schedule" => input with { StartAt = activity.StartAt.AddHours(1), EndAt = activity.EndAt.AddHours(1) },
            "credit" => input with { CreditSessions = 1 },
            _ => input with { Capacity = 1 }
        };
        Assert.Equal(expectedCode, await TryUpdate(activity, input));
        var saved = await database.Use<ActivityService, ActivityDto>(service => service.GetAsync(activity.Id, false, default));
        Assert.Equal(activity.StartAt, saved.StartAt);
        Assert.Equal(activity.CreditSessions, saved.CreditSessions);
        Assert.Equal(2, saved.Capacity);
    }

    [Fact]
    public async Task T10_AdjacentActivitiesCanBothBeRegistered()
    {
        var student = await database.CreateStudent();
        var first = await database.CreateActivity();
        var next = await database.Use<ActivityService, ActivityDto>(service => service.CreateAsync(database.AdminId,
            PostgresTestDatabase.Input(first) with { Title = "Liền giờ DEMO", StartAt = first.EndAt, EndAt = first.EndAt.AddHours(2) }, default));
        await database.Use<ActivityService, ActivityDto>(service => service.TransitionAsync(next.Id, ActivityStatus.Open, default));
        await database.Use<RegistrationService, RegistrationDto>(service => service.RegisterAsync(student.UserId, first.Id, default));
        await database.Use<RegistrationService, RegistrationDto>(service => service.RegisterAsync(student.UserId, next.Id, default));
        Assert.Equal(1, await database.Registrations(first.Id));
        Assert.Equal(1, await database.Registrations(next.Id));
    }

    private async Task<string?> TryRegister(Guid userId, Guid activityId)
    {
        try
        {
            await database.Use<RegistrationService, RegistrationDto>(service => service.RegisterAsync(userId, activityId, default));
            return null;
        }
        catch (AppException error) { return error.Code; }
    }

    private async Task<string?> TryUpdate(ActivityDto activity, ActivityInput input)
    {
        try
        {
            await database.Use<ActivityService, ActivityDto>(service => service.UpdateAsync(activity.Id, input, default));
            return null;
        }
        catch (AppException error) { return error.Code; }
    }
}
