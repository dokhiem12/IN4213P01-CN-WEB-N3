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
