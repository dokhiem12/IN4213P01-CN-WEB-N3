using System.Text.Json;
using StudentLabor.Application;
using StudentLabor.Application.Features.Registrations;
using StudentLabor.Domain;
using Xunit;

namespace StudentLabor.Tests.Unit;

public sealed class ApplicationBusinessTests
{
    [Fact]
    public async Task T34_RegistrationLocksStudentBeforeActivityAndDoesNotRecognizeHours()
    {
        var scenario = new ApplicationScenario();
        var result = await scenario.Registrations.RegisterAsync(scenario.Store.Student.UserId, scenario.Store.Activity.Id, default);
        Assert.Equal(new[] { "student", "activity" }, scenario.Store.LockOrder);
        Assert.Single(scenario.Store.Registrations);
        Assert.Equal(1, result.RemainingSlots);
        Assert.Empty(scenario.Store.Results);
    }

    [Theory]
    [InlineData("closed", "REGISTRATION_CLOSED")]
    [InlineData("started", "ACTIVITY_STARTED")]
    [InlineData("full", "ACTIVITY_FULL")]
    [InlineData("duplicate", "ALREADY_REGISTERED")]
    [InlineData("conflict", "SCHEDULE_CONFLICT")]
    [InlineData("missing-student", "FORBIDDEN")]
    public async Task T34_RegistrationFailureDoesNotWrite(string change, string code)
    {
        var s = new ApplicationScenario();
        switch (change)
        {
            case "closed": s.Store.Activity.Status = ActivityStatus.Closed; break;
            case "started": s.Clock.Now = s.Store.Activity.StartAt; break;
            case "full": s.Store.Registrations.Add(new() { ActivityId = s.Store.Activity.Id, StudentId = Guid.NewGuid() }); s.Store.Activity.Capacity = 1; break;
            case "duplicate": s.Store.Registrations.Add(new() { ActivityId = s.Store.Activity.Id, StudentId = s.Store.Student.Id }); break;
            case "conflict": s.Store.Conflict = true; break;
            case "missing-student": s.Store.StudentLockSucceeds = false; break;
        }
        var before = s.Store.Registrations.Count;
        var error = await Assert.ThrowsAsync<AppException>(() => s.Registrations.RegisterAsync(s.Store.Student.UserId, s.Store.Activity.Id, default));
        Assert.Equal(code, error.Code);
        Assert.Equal(before, s.Store.Registrations.Count);
        Assert.Empty(s.Store.Results);
    }

    [Fact]
    public async Task T34_PendingRequiresOwnerConfirmationAndRepeatedConfirmationReusesRegistration()
    {
        var s = new ApplicationScenario();
        var action = await s.Actions.PrepareAsync(s.Store.Student.UserId, Guid.NewGuid(), s.Store.Activity.Id, default);
        Assert.Empty(s.Store.Registrations);
        var forbidden = await Assert.ThrowsAsync<AppException>(() => s.Actions.ConfirmAsync(Guid.NewGuid(), action.Id, default));
        Assert.Equal("AI_ACTION_NOT_FOUND", forbidden.Code);
        var first = await s.Actions.ConfirmAsync(s.Store.Student.UserId, action.Id, default);
        var second = await s.Actions.ConfirmAsync(s.Store.Student.UserId, action.Id, default);
        Assert.Equal(first, second);
        Assert.Single(s.Store.Registrations);
    }

    [Theory]
    [InlineData("expired", "AI_ACTION_EXPIRED")]
    [InlineData("declined", "AI_ACTION_PROCESSED")]
    [InlineData("changed", "ACTIVITY_CHANGED")]
    public async Task T34_InvalidPendingCannotRegister(string change, string code)
    {
        var s = new ApplicationScenario();
        var action = await s.Actions.PrepareAsync(s.Store.Student.UserId, Guid.NewGuid(), s.Store.Activity.Id, default);
        if (change == "expired") s.Clock.Now = action.ExpiresAt;
        if (change == "declined") await s.Actions.DeclineAsync(s.Store.Student.UserId, action.Id, default);
        if (change == "changed") s.Store.Activity.Location = "CHANGED DEMO";
        var error = await Assert.ThrowsAsync<AppException>(() => s.Actions.ConfirmAsync(s.Store.Student.UserId, action.Id, default));
        Assert.Equal(code, error.Code);
        Assert.Empty(s.Store.Registrations);
    }

    [Fact]
    public async Task T34_PresenceDoesNotAddHoursAndResultIsRecordedOnlyOnce()
    {
        var s = new ApplicationScenario();
        var registration = await s.Registrations.RegisterAsync(s.Store.Student.UserId, s.Store.Activity.Id, default);
        s.Clock.Now = s.Store.Activity.StartAt;
        await s.Participation.MarkAsync(Guid.NewGuid(), s.Store.Activity.Id, registration.Id, AttendanceStatus.Present, default);
        Assert.Empty(s.Store.Results);
        var tooEarly = await Assert.ThrowsAsync<AppException>(() => s.Participation.ConfirmAsync(Guid.NewGuid(), s.Store.Activity.Id, registration.Id, default));
        Assert.Equal("ACTIVITY_NOT_ENDED", tooEarly.Code);
        s.Clock.Now = s.Store.Activity.EndAt;
        s.Store.Activity.Status = ActivityStatus.Closed;
        var first = await s.Participation.ConfirmAsync(Guid.NewGuid(), s.Store.Activity.Id, registration.Id, default);
        var second = await s.Participation.ConfirmAsync(Guid.NewGuid(), s.Store.Activity.Id, registration.Id, default);
        Assert.True(second.Unchanged);
        Assert.Equal(first, second with { Unchanged = false });
        Assert.Equal(3, first.TotalRecognizedSessions);
        Assert.Single(s.Store.Results);
        var locked = await Assert.ThrowsAsync<AppException>(() => s.Participation.MarkAsync(Guid.NewGuid(), s.Store.Activity.Id, registration.Id, AttendanceStatus.Absent, default));
        Assert.Equal("ATTENDANCE_LOCKED", locked.Code);
    }

    [Fact]
    public async Task T34_AbsenceCannotBeRecognized()
    {
        var s = new ApplicationScenario();
        var registration = await s.Registrations.RegisterAsync(s.Store.Student.UserId, s.Store.Activity.Id, default);
        s.Clock.Now = s.Store.Activity.EndAt;
        s.Store.Activity.Status = ActivityStatus.Closed;
        await s.Participation.MarkAsync(Guid.NewGuid(), s.Store.Activity.Id, registration.Id, AttendanceStatus.Absent, default);
        var error = await Assert.ThrowsAsync<AppException>(() => s.Participation.ConfirmAsync(Guid.NewGuid(), s.Store.Activity.Id, registration.Id, default));
        Assert.Equal("NOT_PRESENT", error.Code);
        Assert.Empty(s.Store.Results);
    }
}
