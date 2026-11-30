using StudentLabor.Application;
using StudentLabor.Application.Features.Activities;
using StudentLabor.Application.Features.Registrations;
using StudentLabor.Domain;
using Xunit;

namespace StudentLabor.Tests;

[Trait("Category", "Postgres")]
public sealed class ParticipationRulesTests(PostgresTestDatabase database) : IClassFixture<PostgresTestDatabase>
{
    [Fact]
    public async Task T14_AttendanceBeforeStartAndUnknownRegistrationAreRejected()
    {
        var student = await database.CreateStudent();
        var activity = await database.CreateActivity();
        var registration = await database.Use<RegistrationService, RegistrationDto>(service => service.RegisterAsync(student.UserId, activity.Id, default));
        var early = await Assert.ThrowsAsync<AppException>(() => Mark(activity.Id, registration.Id, AttendanceStatus.Present));
        Assert.Equal("ACTIVITY_NOT_STARTED", early.Code);
        var missing = await Assert.ThrowsAsync<AppException>(() => Mark(activity.Id, Guid.NewGuid(), AttendanceStatus.Present));
        Assert.Equal(404, missing.Status);
    }

    [Fact]
    public async Task T15_T16_T18_ResultRequiresEndClosureAndPresence()
    {
        var student = await database.CreateStudent();
        var activity = await database.CreateActivity();
        var registration = await database.Use<RegistrationService, RegistrationDto>(service => service.RegisterAsync(student.UserId, activity.Id, default));
        database.Clock.Now = activity.StartAt;
        await Mark(activity.Id, registration.Id, AttendanceStatus.Absent);
        await Mark(activity.Id, registration.Id, AttendanceStatus.Present);
        await Mark(activity.Id, registration.Id, AttendanceStatus.Present);
        var early = await Assert.ThrowsAsync<AppException>(() => Confirm(activity.Id, registration.Id));
        Assert.Equal("ACTIVITY_NOT_ENDED", early.Code);
        database.Clock.Now = activity.EndAt;
        var open = await Assert.ThrowsAsync<AppException>(() => Confirm(activity.Id, registration.Id));
        Assert.Equal("ACTIVITY_NOT_CLOSED", open.Code);
        await database.Use<ActivityService, ActivityDto>(service => service.TransitionAsync(activity.Id, ActivityStatus.Closed, default));
        var unresolved = await Assert.ThrowsAsync<AppException>(() => database.Use<ActivityService, ActivityDto>(
            service => service.TransitionAsync(activity.Id, ActivityStatus.Completed, default)));
        Assert.Equal("UNRESOLVED_REGISTRATIONS", unresolved.Code);
        await Mark(activity.Id, registration.Id, AttendanceStatus.Absent);
        var absent = await Assert.ThrowsAsync<AppException>(() => Confirm(activity.Id, registration.Id));
        Assert.Equal("NOT_PRESENT", absent.Code);
        await Mark(activity.Id, registration.Id, AttendanceStatus.Present);
        Assert.Equal(0, (await database.Use<RegistrationService, StudentDashboard>(service =>
            service.StudentDashboardAsync(student.UserId, default))).TotalRecognizedSessions);
        var result = await Confirm(activity.Id, registration.Id);
        Assert.Equal(2, result.RecognizedSessions);
        Assert.Equal(2, result.TotalRecognizedSessions);
        await database.Use<ActivityService, ActivityDto>(service => service.TransitionAsync(activity.Id, ActivityStatus.Completed, default));
        var repeated = await Confirm(activity.Id, registration.Id);
        Assert.Equal(result.ConfirmedAt, repeated.ConfirmedAt);
        Assert.Equal(2, repeated.TotalRecognizedSessions);
    }

    [Fact]
    public async Task T18_AbsentIsFinalWithoutRecognizedSessions()
    {
        var student = await database.CreateStudent();
        var activity = await database.CreateActivity();
        var registration = await database.Use<RegistrationService, RegistrationDto>(service => service.RegisterAsync(student.UserId, activity.Id, default));
        database.Clock.Now = activity.EndAt;
        await Mark(activity.Id, registration.Id, AttendanceStatus.Absent);
        await database.Use<ActivityService, ActivityDto>(service => service.TransitionAsync(activity.Id, ActivityStatus.Closed, default));
        await database.Use<ActivityService, ActivityDto>(service => service.TransitionAsync(activity.Id, ActivityStatus.Completed, default));
        var totals = await database.Use<RegistrationService, StudentDashboard>(service => service.StudentDashboardAsync(student.UserId, default));
        Assert.Equal(0, totals.TotalRecognizedSessions);
        Assert.Equal(0, totals.CompletedCount);
    }

    private Task<AttendanceDto> Mark(Guid activity, Guid registration, AttendanceStatus status) =>
        database.Use<ParticipationService, AttendanceDto>(service =>
            service.MarkAsync(database.AdminId, activity, registration, status, default));

    private Task<ResultDto> Confirm(Guid activity, Guid registration) =>
        database.Use<ParticipationService, ResultDto>(service =>
            service.ConfirmAsync(database.AdminId, activity, registration, default));
}
