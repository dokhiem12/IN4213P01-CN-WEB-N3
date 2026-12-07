using StudentLabor.Application;
using StudentLabor.Application.Features.Activities;
using StudentLabor.Application.Features.AI;
using StudentLabor.Application.Features.Registrations;
using StudentLabor.Domain;
using Xunit;

namespace StudentLabor.Tests;

[Trait("Category", "Postgres")]
public sealed class RegistrationCancellationTests(PostgresTestDatabase database) : IClassFixture<PostgresTestDatabase>
{
    [Fact]
    public async Task ExactCutoffReturnsSlotAndAllowsNewRegistrationWithHistory()
    {
        var student = await database.CreateStudent();
        var activity = await database.CreateActivity(capacity: 1);
        var original = await Register(student.UserId, activity.Id);
        database.Clock.Now = activity.StartAt.AddHours(-24);

        var before = await History(student.UserId);
        Assert.True(Assert.Single(before.Items).CanCancel);
        Assert.Equal(database.Clock.Now, before.Items[0].CancellationDeadline);

        var cancelled = await Cancel(student.UserId, original);
        Assert.Equal(RegistrationStatus.Cancelled, cancelled.Status);
        Assert.Equal(database.Clock.Now, cancelled.CancelledAt);
        Assert.Equal(1, cancelled.RemainingSlots);

        var replacement = await Register(student.UserId, activity.Id);
        Assert.NotEqual(original.Id, replacement.Id);
        var retry = await Cancel(student.UserId, original);
        Assert.Equal(cancelled.CancelledAt, retry.CancelledAt);
        Assert.Equal(0, retry.RemainingSlots);
        var history = await History(student.UserId);
        Assert.Equal(2, history.Items.Count);
        Assert.Single(history.Items, row => row.Id == original.Id && row.Status == RegistrationStatus.Cancelled);
        Assert.Single(history.Items, row => row.Id == replacement.Id && row.Status == RegistrationStatus.Registered);
    }

    [Fact]
    public async Task AtTwentyThreeHoursFiftyNineMinutesCancellationKeepsTheSlot()
    {
        var student = await database.CreateStudent();
        var activity = await database.CreateActivity(capacity: 1);
        var registration = await Register(student.UserId, activity.Id);
        database.Clock.Now = activity.StartAt.AddHours(-24).AddMinutes(1);

        var denied = await Assert.ThrowsAsync<AppException>(() => Cancel(student.UserId, registration));
        Assert.Equal("REGISTRATION_CANCELLATION_DEADLINE_PASSED", denied.Code);
        var row = Assert.Single((await History(student.UserId)).Items);
        Assert.False(row.CanCancel);
        Assert.Equal(RegistrationStatus.Registered, row.Status);
        Assert.Null(row.CancelledAt);
        var saved = await database.Use<ActivityService, ActivityDto>(service => service.GetAsync(activity.Id, true, default));
        Assert.Equal(0, saved.RemainingSlots);
    }

    [Fact]
    public async Task CancellationOnlyAffectsOwnedRegistrationAndOneStudentCanTakeReturnedLastSlot()
    {
        var originalStudent = await database.CreateStudent();
        var first = await database.CreateStudent();
        var second = await database.CreateStudent();
        var activity = await database.CreateActivity(capacity: 1);
        var registration = await Register(originalStudent.UserId, activity.Id);

        var denied = await Assert.ThrowsAsync<AppException>(() => Cancel(first.UserId, registration));
        Assert.Equal(404, denied.Status);
        await Cancel(originalStudent.UserId, registration);

        var outcomes = await Task.WhenAll(Compete(first.UserId), Compete(second.UserId));
        Assert.Single(outcomes, error => error is null);
        Assert.Single(outcomes, error => error == "ACTIVITY_FULL");
        Assert.Equal(2, await database.Registrations(activity.Id));

        async Task<string?> Compete(Guid userId)
        {
            try
            {
                await Register(userId, activity.Id);
                return null;
            }
            catch (AppException error) { return error.Code; }
        }
    }

    [Fact]
    public async Task AConfirmedAiActionCannotReactivateAnAttemptAfterCancellation()
    {
        var student = await database.CreateStudent();
        var activity = await database.CreateActivity();
        var action = await database.Prepare(student.UserId, activity.Id);
        Task<RegistrationDto> Confirm() => database.Use<AiActions, RegistrationDto>(
            service => service.ConfirmAsync(student.UserId, action.Id, default));

        var confirmed = await Confirm();
        await Cancel(student.UserId, confirmed);
        var repeated = await Confirm();
        Assert.Equal(confirmed.Id, repeated.Id);
        Assert.Equal(RegistrationStatus.Cancelled, repeated.Status);
        Assert.NotNull(repeated.CancelledAt);
        Assert.Equal(activity.Capacity, repeated.RemainingSlots);
        Assert.Equal(1, await database.Registrations(activity.Id));
    }

    [Fact]
    public async Task SeparateRegistrationDeadlineAffectsDiscoveryAndWritesAtTheSameInstant()
    {
        var student = await database.CreateStudent();
        var activity = await database.CreateActivity();
        var deadline = activity.StartAt.AddDays(-1);
        await database.Use<ActivityService, ActivityDto>(service => service.UpdateAsync(activity.Id,
            PostgresTestDatabase.Input(activity) with { RegistrationDeadline = deadline }, default));
        Task<Page<ActivityDto>> Discover() => database.Use<ActivityService, Page<ActivityDto>>(
            service => service.ListAsync(new(Search: activity.Title), true, true, default));

        database.Clock.Now = deadline.AddMinutes(-1);
        Assert.Single((await Discover()).Items);
        database.Clock.Now = deadline;
        Assert.Empty((await Discover()).Items);
        var details = await database.Use<RegistrationService, ActivityDto>(
            service => service.GetDetailsAsync(student.UserId, activity.Id, default));
        Assert.Equal(deadline, details.RegistrationDeadline);
        Assert.Equal("REGISTRATION_DEADLINE_PASSED", details.RegistrationBlockCode);
        var denied = await Assert.ThrowsAsync<AppException>(() => Register(student.UserId, activity.Id));
        Assert.Equal(details.RegistrationBlockCode, denied.Code);
    }

    private Task<RegistrationDto> Register(Guid userId, Guid activityId) =>
        database.Use<RegistrationService, RegistrationDto>(service => service.RegisterAsync(userId, activityId, default));

    private Task<RegistrationDto> Cancel(Guid userId, RegistrationDto registration) =>
        database.Use<RegistrationService, RegistrationDto>(service =>
            service.CancelAsync(userId, registration.ActivityId, registration.Id, default));

    private Task<Page<HistoryItem>> History(Guid userId) =>
        database.Use<RegistrationService, Page<HistoryItem>>(service =>
            service.MyHistoryAsync(userId, null, 1, null, null, default));
}
