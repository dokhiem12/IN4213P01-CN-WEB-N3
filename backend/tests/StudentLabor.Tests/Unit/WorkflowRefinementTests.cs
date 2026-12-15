using StudentLabor.Application;
using StudentLabor.Application.Features.Activities;
using StudentLabor.Domain;
using Xunit;

namespace StudentLabor.Tests.Unit;

// Unit coverage for the lifecycle phase, cancellation deadline exposure, registration deadline
// validation and the bulk absence action. PostgreSQL behaviour is covered in WorkflowRefinementPostgresTests.
public sealed class WorkflowRefinementTests
{
    [Theory]
    [InlineData(ActivityStatus.Draft, -2, ActivityPhase.Draft)]
    [InlineData(ActivityStatus.Open, -2, ActivityPhase.Open)]
    [InlineData(ActivityStatus.Closed, -2, ActivityPhase.RosterLocked)]
    [InlineData(ActivityStatus.Closed, 0, ActivityPhase.InProgress)]
    [InlineData(ActivityStatus.Open, 1, ActivityPhase.InProgress)]
    [InlineData(ActivityStatus.Closed, 3, ActivityPhase.AwaitingResults)]
    [InlineData(ActivityStatus.Open, 5, ActivityPhase.AwaitingResults)]
    [InlineData(ActivityStatus.Completed, 5, ActivityPhase.Completed)]
    [InlineData(ActivityStatus.Cancelled, -2, ActivityPhase.Cancelled)]
    public void PhaseIsDerivedFromStoredStatusAndTime(ActivityStatus status, int hoursFromStart, ActivityPhase expected)
    {
        var scenario = new ApplicationScenario();
        var activity = scenario.Store.Activity; // 3-hour window
        activity.Status = status;
        var now = activity.StartAt.AddHours(hoursFromStart);

        Assert.Equal(expected, activity.PhaseAt(now));
        Assert.Equal(expected, ActivityService.Describe(activity, 0, now).Phase);
    }

    [Fact]
    public async Task DetailsExposeTheSameSelfCancellationDeadlineThatCancellationEnforces()
    {
        var scenario = new ApplicationScenario();
        var activity = scenario.Store.Activity;

        var details = await scenario.Registrations.GetDetailsAsync(scenario.Store.Student.UserId, activity.Id, default);

        Assert.Equal(activity.StartAt.AddHours(-24), details.SelfCancellationDeadline);
        Assert.Equal(Application.Features.Registrations.RegistrationRules.CancellationDeadline(activity.StartAt),
            details.SelfCancellationDeadline);
    }

    [Fact]
    public async Task CreateRejectsARegistrationDeadlineThatHasAlreadyPassed()
    {
        var scenario = new ApplicationScenario();
        var input = Input(scenario.Store.Activity) with { RegistrationDeadline = scenario.Clock.Now };

        var error = await Assert.ThrowsAsync<AppException>(() => scenario.Activities.CreateAsync(Guid.NewGuid(), input, default));

        Assert.Equal("VALIDATION_ERROR", error.Code);
        Assert.Contains("registrationDeadline", error.FieldErrors!.Keys);
    }

    [Fact]
    public async Task UpdateKeepsAnExistingPastDeadlineButRejectsMovingItIntoThePast()
    {
        var scenario = new ApplicationScenario();
        var activity = scenario.Store.Activity;
        var originalDeadline = scenario.Clock.Now.AddHours(1);
        activity.RegistrationDeadline = originalDeadline;
        scenario.Clock.Now = originalDeadline.AddHours(1);

        var kept = await scenario.Activities.UpdateAsync(activity.Id,
            Input(activity) with { Title = "UNIT DEMO EDIT", RegistrationDeadline = originalDeadline }, default);
        Assert.Equal("UNIT DEMO EDIT", kept.Title);
        Assert.Equal(originalDeadline, kept.RegistrationDeadline);

        var error = await Assert.ThrowsAsync<AppException>(() => scenario.Activities.UpdateAsync(activity.Id,
            Input(activity) with { RegistrationDeadline = scenario.Clock.Now.AddMinutes(-1) }, default));
        Assert.Contains("registrationDeadline", error.FieldErrors!.Keys);
        Assert.Equal(originalDeadline, activity.RegistrationDeadline);
    }

    [Fact]
    public async Task BulkAbsenceWaitsForTheEndAndOnlyTouchesRegistrationsWithoutAttendance()
    {
        var scenario = new ApplicationScenario();
        var activity = scenario.Store.Activity;
        activity.Status = ActivityStatus.Closed;
        activity.Capacity = 5;
        var noShow = Add(scenario, RegistrationStatus.Registered);
        var checkedIn = Add(scenario, RegistrationStatus.Registered);
        var cancelled = Add(scenario, RegistrationStatus.Cancelled);
        scenario.Store.Attendances.Add(new Attendance
        {
            RegistrationId = checkedIn.Id, Status = AttendanceStatus.Present, MarkedBy = Guid.NewGuid(),
            MarkedAt = activity.StartAt, CheckedInAt = activity.StartAt, CheckedInBy = Guid.NewGuid()
        });
        var adminId = Guid.NewGuid();

        scenario.Clock.Now = activity.EndAt.AddMinutes(-1);
        var early = await Assert.ThrowsAsync<AppException>(() =>
            scenario.Participation.MarkUnrecordedAbsentAsync(adminId, activity.Id, default));
        Assert.Equal("ACTIVITY_NOT_ENDED", early.Code);
        Assert.Single(scenario.Store.Attendances);

        scenario.Clock.Now = activity.EndAt;
        var first = await scenario.Participation.MarkUnrecordedAbsentAsync(adminId, activity.Id, default);
        Assert.Equal(1, first.MarkedCount);
        Assert.Equal(RegistrationStatus.Absent, noShow.Status);
        Assert.Equal(RegistrationStatus.Registered, checkedIn.Status);
        Assert.Equal(RegistrationStatus.Cancelled, cancelled.Status);
        var absence = Assert.Single(scenario.Store.Attendances, x => x.RegistrationId == noShow.Id);
        Assert.Equal(AttendanceStatus.Absent, absence.Status);
        Assert.Equal(adminId, absence.MarkedBy);
        Assert.Empty(scenario.Store.Results);

        var repeated = await scenario.Participation.MarkUnrecordedAbsentAsync(adminId, activity.Id, default);
        Assert.Equal(0, repeated.MarkedCount);
        Assert.Equal(2, scenario.Store.Attendances.Count);
    }

    [Theory]
    [InlineData(ActivityStatus.Draft)]
    [InlineData(ActivityStatus.Completed)]
    [InlineData(ActivityStatus.Cancelled)]
    public async Task BulkAbsenceIsRejectedOutsidePublishedUnfinishedActivities(ActivityStatus status)
    {
        var scenario = new ApplicationScenario();
        var activity = scenario.Store.Activity;
        activity.Status = status;
        Add(scenario, RegistrationStatus.Registered);
        scenario.Clock.Now = activity.EndAt.AddHours(1);

        var error = await Assert.ThrowsAsync<AppException>(() =>
            scenario.Participation.MarkUnrecordedAbsentAsync(Guid.NewGuid(), activity.Id, default));

        Assert.Equal("ATTENDANCE_LOCKED", error.Code);
        Assert.Empty(scenario.Store.Attendances);
    }

    [Fact]
    public async Task OrganizerRemovalBeforeStartReturnsTheSlotAndBlocksSelfRegistration()
    {
        var scenario = new ApplicationScenario();
        var activity = scenario.Store.Activity;
        var userId = scenario.Store.Student.UserId;
        var registration = await scenario.Registrations.RegisterAsync(userId, activity.Id, default);
        var adminId = Guid.NewGuid();

        var missingReason = await Assert.ThrowsAsync<AppException>(() =>
            scenario.Registrations.RemoveAsync(adminId, activity.Id, registration.Id, new("  "), default));
        Assert.Contains("reason", missingReason.FieldErrors!.Keys);

        var removed = await scenario.Registrations.RemoveAsync(adminId, activity.Id, registration.Id,
            new("Trùng lịch thi DEMO"), default);
        Assert.Equal(RegistrationStatus.Cancelled, removed.Status);
        Assert.Equal(activity.Capacity, removed.RemainingSlots);
        var stored = Assert.Single(scenario.Store.Registrations);
        Assert.Equal(adminId, stored.RemovedBy);
        Assert.Equal("Trùng lịch thi DEMO", stored.RemovalReason);

        var repeated = await scenario.Registrations.RemoveAsync(adminId, activity.Id, registration.Id,
            new("Trùng lịch thi DEMO"), default);
        Assert.Equal(removed.CancelledAt, repeated.CancelledAt);

        var details = await scenario.Registrations.GetDetailsAsync(userId, activity.Id, default);
        Assert.Equal("REMOVED_BY_ORGANIZER", details.RegistrationBlockCode);
        var blocked = await Assert.ThrowsAsync<AppException>(() =>
            scenario.Registrations.RegisterAsync(userId, activity.Id, default));
        Assert.Equal("REMOVED_BY_ORGANIZER", blocked.Code);
        Assert.Single(scenario.Store.Registrations);
    }

    [Fact]
    public async Task OrganizerRemovalIsRejectedOnceTheActivityHasStarted()
    {
        var scenario = new ApplicationScenario();
        var activity = scenario.Store.Activity;
        var registration = await scenario.Registrations.RegisterAsync(scenario.Store.Student.UserId, activity.Id, default);
        scenario.Clock.Now = activity.StartAt;

        var error = await Assert.ThrowsAsync<AppException>(() => scenario.Registrations.RemoveAsync(Guid.NewGuid(),
            activity.Id, registration.Id, new("DEMO"), default));

        Assert.Equal("ACTIVITY_STARTED", error.Code);
        Assert.Equal(RegistrationStatus.Registered, Assert.Single(scenario.Store.Registrations).Status);
    }

    [Fact]
    public async Task VisitTimeMayPrecedeTheRegistrationButNotBeInTheFuture()
    {
        var scenario = new ApplicationScenario();
        var activity = scenario.Store.Activity;
        activity.Status = ActivityStatus.Closed;
        scenario.Clock.Now = activity.EndAt.AddDays(3);
        var registration = Add(scenario, RegistrationStatus.Registered); // registered "now", after the activity
        var admin = Guid.NewGuid();

        var visit = await scenario.Participation.RecordVisitAsync(admin, activity.Id, registration.Id,
            new(AttendanceVisitKind.CheckIn, activity.StartAt.AddMinutes(-30)), default);
        Assert.Equal(activity.StartAt.AddMinutes(-30), visit.CheckedInAt);

        var future = await Assert.ThrowsAsync<AppException>(() => scenario.Participation.RecordVisitAsync(admin,
            activity.Id, registration.Id, new(AttendanceVisitKind.CheckOut, scenario.Clock.Now.AddMinutes(1)), default));
        Assert.Contains("occurredAt", future.FieldErrors!.Keys);
    }

    [Fact]
    public async Task ResetClearsOneVisitOrTheWholeEntryUntilTheResultIsConfirmed()
    {
        var scenario = new ApplicationScenario();
        var activity = scenario.Store.Activity;
        activity.Status = ActivityStatus.Closed;
        scenario.Clock.Now = activity.EndAt;
        var registration = Add(scenario, RegistrationStatus.Registered);
        var admin = Guid.NewGuid();
        await scenario.Participation.RecordVisitAsync(admin, activity.Id, registration.Id, new(AttendanceVisitKind.CheckIn, activity.StartAt), default);
        await scenario.Participation.RecordVisitAsync(admin, activity.Id, registration.Id, new(AttendanceVisitKind.CheckOut, activity.EndAt), default);

        var partial = await scenario.Participation.ResetAsync(admin, activity.Id, registration.Id, new(AttendanceVisitKind.CheckOut), default);
        Assert.NotNull(partial);
        Assert.Equal(activity.StartAt, partial.CheckedInAt);
        Assert.Null(partial.CheckedOutAt);

        Assert.Null(await scenario.Participation.ResetAsync(admin, activity.Id, registration.Id, new(null), default));
        Assert.Empty(scenario.Store.Attendances);
        Assert.Equal(RegistrationStatus.Registered, registration.Status);

        await scenario.Participation.MarkAsync(admin, activity.Id, registration.Id, AttendanceStatus.Absent, default);
        Assert.Equal(RegistrationStatus.Absent, registration.Status);
        Assert.Null(await scenario.Participation.ResetAsync(admin, activity.Id, registration.Id, new(null), default));
        Assert.Equal(RegistrationStatus.Registered, registration.Status);
        Assert.Empty(scenario.Store.Attendances);

        await scenario.Participation.RecordVisitAsync(admin, activity.Id, registration.Id, new(AttendanceVisitKind.CheckIn, activity.StartAt), default);
        await scenario.Participation.ConfirmAsync(admin, activity.Id, registration.Id, default);
        var locked = await Assert.ThrowsAsync<AppException>(() =>
            scenario.Participation.ResetAsync(admin, activity.Id, registration.Id, new(null), default));
        Assert.Equal("ATTENDANCE_LOCKED", locked.Code);
        Assert.Single(scenario.Store.Attendances);
    }

    [Fact]
    public async Task BulkConfirmationRecognizesFullCreditOnlyForPresentRegistrationsWithoutResult()
    {
        var scenario = new ApplicationScenario();
        var activity = scenario.Store.Activity;
        activity.Capacity = 5;
        var admin = Guid.NewGuid();
        var present = Add(scenario, RegistrationStatus.Registered);
        var partial = Add(scenario, RegistrationStatus.Registered);
        var absent = Add(scenario, RegistrationStatus.Registered);
        var unrecorded = Add(scenario, RegistrationStatus.Registered);
        scenario.Clock.Now = activity.EndAt;
        activity.Status = ActivityStatus.Open;
        foreach (var item in new[] { present, partial })
            await scenario.Participation.RecordVisitAsync(admin, activity.Id, item.Id, new(AttendanceVisitKind.CheckIn, activity.StartAt), default);
        await scenario.Participation.MarkAsync(admin, activity.Id, absent.Id, AttendanceStatus.Absent, default);

        // Extended spec: an ended activity accepts results even if registration was never closed.
        await scenario.Participation.ConfirmAsync(admin, activity.Id, partial.Id, default, new(1, "Hoàn thành một phần DEMO"));

        var confirmed = await scenario.Participation.ConfirmPresentAsync(admin, activity.Id, default);

        Assert.Equal(1, confirmed.ConfirmedCount);
        Assert.Equal(3, Assert.Single(scenario.Store.Results, x => x.RegistrationId == present.Id).RecognizedSessions);
        Assert.Equal(1, Assert.Single(scenario.Store.Results, x => x.RegistrationId == partial.Id).RecognizedSessions);
        Assert.Equal(RegistrationStatus.Completed, present.Status);
        Assert.Equal(RegistrationStatus.Absent, absent.Status);
        Assert.Equal(RegistrationStatus.Registered, unrecorded.Status);
        Assert.Equal(0, (await scenario.Participation.ConfirmPresentAsync(admin, activity.Id, default)).ConfirmedCount);
    }

    [Fact]
    public async Task BulkConfirmationWaitsForTheEnd()
    {
        var scenario = new ApplicationScenario();
        scenario.Store.Activity.Status = ActivityStatus.Closed;
        scenario.Clock.Now = scenario.Store.Activity.EndAt.AddMinutes(-1);

        var error = await Assert.ThrowsAsync<AppException>(() =>
            scenario.Participation.ConfirmPresentAsync(Guid.NewGuid(), scenario.Store.Activity.Id, default));

        Assert.Equal("ACTIVITY_NOT_ENDED", error.Code);
    }

    [Fact]
    public async Task RestoreCreatesANewRegistrationAndLiftsTheSelfRegistrationBlock()
    {
        var scenario = new ApplicationScenario();
        var activity = scenario.Store.Activity;
        var userId = scenario.Store.Student.UserId;
        var admin = Guid.NewGuid();
        var original = await scenario.Registrations.RegisterAsync(userId, activity.Id, default);

        var notRemoved = await Assert.ThrowsAsync<AppException>(() =>
            scenario.Registrations.RestoreAsync(admin, activity.Id, original.Id, default));
        Assert.Equal("REGISTRATION_NOT_REMOVED", notRemoved.Code);

        await scenario.Registrations.RemoveAsync(admin, activity.Id, original.Id, new("Nhầm danh sách DEMO"), default);
        var restored = await scenario.Registrations.RestoreAsync(admin, activity.Id, original.Id, default);

        Assert.NotEqual(original.Id, restored.Id);
        Assert.Equal(RegistrationStatus.Registered, restored.Status);
        Assert.Equal(2, scenario.Store.Registrations.Count);
        Assert.Equal(admin, scenario.Store.Registrations.Single(x => x.Id == restored.Id).AssignedBy);
        var again = await Assert.ThrowsAsync<AppException>(() =>
            scenario.Registrations.RestoreAsync(admin, activity.Id, original.Id, default));
        Assert.Equal("ALREADY_REGISTERED", again.Code);

        await scenario.Registrations.CancelAsync(userId, activity.Id, restored.Id, default);
        var details = await scenario.Registrations.GetDetailsAsync(userId, activity.Id, default);
        Assert.Null(details.RegistrationBlockCode);
    }

    [Fact]
    public async Task RestoreRechecksCapacityAndStart()
    {
        var scenario = new ApplicationScenario();
        var activity = scenario.Store.Activity;
        activity.Capacity = 1;
        var admin = Guid.NewGuid();
        var original = await scenario.Registrations.RegisterAsync(scenario.Store.Student.UserId, activity.Id, default);
        await scenario.Registrations.RemoveAsync(admin, activity.Id, original.Id, new("DEMO"), default);
        var other = Add(scenario, RegistrationStatus.Registered);

        var full = await Assert.ThrowsAsync<AppException>(() => scenario.Registrations.RestoreAsync(admin, activity.Id, original.Id, default));
        Assert.Equal("ACTIVITY_FULL", full.Code);

        other.Status = RegistrationStatus.Cancelled;
        scenario.Clock.Now = activity.StartAt;
        var started = await Assert.ThrowsAsync<AppException>(() => scenario.Registrations.RestoreAsync(admin, activity.Id, original.Id, default));
        Assert.Equal("ACTIVITY_STARTED", started.Code);
        Assert.Equal(2, scenario.Store.Registrations.Count);
    }

    [Fact]
    public async Task AnEndedOpenActivityCanBeFinalizedWithoutClosingFirst()
    {
        var scenario = new ApplicationScenario();
        var activity = scenario.Store.Activity;
        var registration = Add(scenario, RegistrationStatus.Registered);
        var admin = Guid.NewGuid();
        scenario.Clock.Now = activity.EndAt;

        await scenario.Participation.RecordVisitAsync(admin, activity.Id, registration.Id, new(AttendanceVisitKind.CheckIn, activity.StartAt), default);
        await scenario.Participation.ConfirmAsync(admin, activity.Id, registration.Id, default);
        var completed = await scenario.Activities.TransitionAsync(activity.Id, ActivityStatus.Completed, default);

        Assert.Equal(ActivityStatus.Completed, completed.Status);
        var locked = await Assert.ThrowsAsync<AppException>(() =>
            scenario.Participation.ConfirmPresentAsync(admin, activity.Id, default));
        Assert.Equal("RESULTS_LOCKED", locked.Code);
    }

    [Fact]
    public async Task AnOpenActivityCannotBeFinalizedBeforeItEnds()
    {
        var scenario = new ApplicationScenario();
        scenario.Clock.Now = scenario.Store.Activity.StartAt;

        var error = await Assert.ThrowsAsync<AppException>(() =>
            scenario.Activities.TransitionAsync(scenario.Store.Activity.Id, ActivityStatus.Completed, default));

        Assert.Equal("ACTIVITY_NOT_ENDED", error.Code);
    }

    [Theory]
    [InlineData("text", null)]
    [InlineData("capacity", "ACTIVITY_LOCKED")]
    [InlineData("schedule", "ACTIVITY_LOCKED")]
    [InlineData("eligibility", "ACTIVITY_LOCKED")]
    public async Task AfterTheStartOnlyDescriptiveFieldsCanChange(string change, string? expectedCode)
    {
        var scenario = new ApplicationScenario();
        var activity = scenario.Store.Activity;
        scenario.Clock.Now = activity.StartAt.AddMinutes(30);
        var input = Input(activity);
        input = change switch
        {
            "text" => input with { Title = "Đổi tên DEMO", Description = "Mô tả mới DEMO", Location = "Cổng sau DEMO" },
            "capacity" => input with { Capacity = activity.Capacity + 1 },
            "schedule" => input with { EndAt = activity.EndAt.AddHours(1) },
            _ => input with { EligibleFaculty = "DEMO" }
        };

        if (expectedCode is null)
        {
            var updated = await scenario.Activities.UpdateAsync(activity.Id, input, default);
            Assert.Equal(("Đổi tên DEMO", "Cổng sau DEMO"), (updated.Title, updated.Location));
            return;
        }
        var error = await Assert.ThrowsAsync<AppException>(() => scenario.Activities.UpdateAsync(activity.Id, input, default));
        Assert.Equal(expectedCode, error.Code);
        Assert.Equal("UNIT DEMO", activity.Title);
    }

    [Fact]
    public async Task CompletedActivitiesStayLockedForEditing()
    {
        var scenario = new ApplicationScenario();
        var activity = scenario.Store.Activity;
        activity.Status = ActivityStatus.Completed;
        scenario.Clock.Now = activity.EndAt.AddDays(1);

        var error = await Assert.ThrowsAsync<AppException>(() =>
            scenario.Activities.UpdateAsync(activity.Id, Input(activity) with { Title = "DEMO" }, default));

        Assert.Equal("ACTIVITY_LOCKED", error.Code);
    }

    private static LaborRegistration Add(ApplicationScenario scenario, RegistrationStatus status)
    {
        var registration = new LaborRegistration
        {
            ActivityId = scenario.Store.Activity.Id,
            StudentId = Guid.NewGuid(),
            Status = status,
            RegisteredAt = scenario.Clock.Now,
            CancelledAt = status == RegistrationStatus.Cancelled ? scenario.Clock.Now : null
        };
        scenario.Store.Registrations.Add(registration);
        return registration;
    }

    private static ActivityInput Input(LaborActivity activity) =>
        new(activity.Title, activity.Description, activity.Location, activity.StartAt, activity.EndAt,
            activity.CreditSessions, activity.Capacity, activity.RegistrationDeadline, activity.EnrollmentMode,
            activity.EligibleFaculty, activity.EligibleClassName, activity.CompletionCriteria);
}
