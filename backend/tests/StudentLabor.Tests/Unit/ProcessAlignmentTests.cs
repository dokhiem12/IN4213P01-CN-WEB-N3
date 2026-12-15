using StudentLabor.Application;
using StudentLabor.Application.Features.Activities;
using StudentLabor.Application.Features.Registrations;
using StudentLabor.Domain;
using Xunit;

namespace StudentLabor.Tests.Unit;

// Unit coverage for the rules taken from the current labor process description: reserved Saturday
// afternoon, late check-in, rain handling, work-area inspection, reduced requirement and certificates.
public sealed class ProcessAlignmentTests
{
    private static readonly TimeSpan Vietnam = TimeSpan.FromHours(7);

    [Theory]
    [InlineData(2030, 1, 5, 14, 2, true)]   // Saturday afternoon
    [InlineData(2030, 1, 5, 12, 2, true)]   // Saturday, runs into the afternoon
    [InlineData(2030, 1, 5, 7, 2, false)]   // Saturday morning
    [InlineData(2030, 1, 5, 17, 2, false)]  // Saturday, starts when the reserved time ends
    [InlineData(2030, 1, 4, 14, 2, false)]  // Friday afternoon
    public void SaturdayAfternoonIsReserved(int year, int month, int day, int hour, int hours, bool reserved)
    {
        var start = new DateTimeOffset(year, month, day, hour, 0, 0, Vietnam);

        Assert.Equal(reserved, LaborCalendar.OverlapsReservedTime(start, start.AddHours(hours)));
    }

    [Fact]
    public async Task CreatingAnActivityOnSaturdayAfternoonIsRejected()
    {
        var scenario = new ApplicationScenario();
        var start = new DateTimeOffset(2030, 1, 5, 14, 0, 0, Vietnam);
        var input = Input(scenario.Store.Activity) with { StartAt = start, EndAt = start.AddHours(2) };

        var error = await Assert.ThrowsAsync<AppException>(() => scenario.Activities.CreateAsync(Guid.NewGuid(), input, default));

        Assert.Equal("VALIDATION_ERROR", error.Code);
        Assert.Contains("startAt", error.FieldErrors!.Keys);
    }

    [Fact]
    public async Task AnExistingScheduleInsideTheReservedTimeStaysEditable()
    {
        var scenario = new ApplicationScenario();
        var activity = scenario.Store.Activity;
        activity.StartAt = new DateTimeOffset(2030, 1, 5, 14, 0, 0, Vietnam);
        activity.EndAt = activity.StartAt.AddHours(2);

        var updated = await scenario.Activities.UpdateAsync(activity.Id, Input(activity) with { Title = "Tên mới DEMO" }, default);

        Assert.Equal("Tên mới DEMO", updated.Title);
    }

    [Fact]
    public void CheckInAfterTheFifteenMinuteRollCallIsLate()
    {
        var activity = new ApplicationScenario().Store.Activity;

        Assert.False(activity.IsLateCheckIn(null));
        Assert.False(activity.IsLateCheckIn(activity.StartAt.AddMinutes(15)));
        Assert.True(activity.IsLateCheckIn(activity.StartAt.AddMinutes(16)));
    }

    [Fact]
    public void CertificatesAreCollectedFromTheNextLocalDay()
    {
        var lateEvening = new DateTimeOffset(2030, 1, 5, 23, 30, 0, Vietnam);

        Assert.Equal(new DateTimeOffset(2030, 1, 6, 0, 0, 0, Vietnam), LaborCalendar.NextLocalDay(lateEvening));
    }

    [Theory]
    [InlineData(WeatherCondition.HeavyRain, "Mưa lớn")]
    [InlineData(WeatherCondition.LightRain, "Mưa nhỏ")]
    public async Task RainCreditsPresentStudentsOnceAndEndsTheActivityEarly(WeatherCondition condition, string reason)
    {
        var scenario = new ApplicationScenario();
        var activity = scenario.Store.Activity;
        var present = Add(scenario);
        var notArrived = Add(scenario);
        scenario.Store.Attendances.Add(new Attendance
        {
            RegistrationId = present.Id, Status = AttendanceStatus.Present,
            CheckedInAt = activity.StartAt, CheckedInBy = Guid.NewGuid(), MarkedAt = activity.StartAt
        });
        scenario.Clock.Now = activity.StartAt.AddMinutes(40);

        var outcome = await scenario.Participation.RecordWeatherAsync(Guid.NewGuid(), activity.Id, new(condition, "DEMO"), default);

        Assert.Equal(1, outcome.ConfirmedCount);
        Assert.Equal(scenario.Clock.Now, outcome.EndedEarlyAt);
        Assert.Equal(ActivityPhase.AwaitingResults, activity.PhaseAt(scenario.Clock.Now));
        var result = Assert.Single(scenario.Store.Results);
        Assert.Equal((present.Id, (decimal)activity.CreditSessions!), (result.RegistrationId, result.RecognizedSessions!.Value));
        Assert.StartsWith(reason, result.RecognitionReason);
        Assert.Equal(scenario.Clock.Now, scenario.Store.Attendances.Single().CheckedOutAt);
        Assert.Equal(RegistrationStatus.Registered, notArrived.Status);

        // The activity ended early, so no-shows can be closed right away.
        var absent = await scenario.Participation.MarkUnrecordedAbsentAsync(Guid.NewGuid(), activity.Id, default);
        Assert.Equal(1, absent.MarkedCount);

        var again = await Assert.ThrowsAsync<AppException>(() =>
            scenario.Participation.RecordWeatherAsync(Guid.NewGuid(), activity.Id, new(condition, null), default));
        Assert.Equal("WEATHER_ALREADY_RECORDED", again.Code);
    }

    [Fact]
    public async Task RainCannotBeRecordedBeforeTheStart()
    {
        var scenario = new ApplicationScenario();

        var error = await Assert.ThrowsAsync<AppException>(() => scenario.Participation.RecordWeatherAsync(Guid.NewGuid(),
            scenario.Store.Activity.Id, new(WeatherCondition.HeavyRain, null), default));

        Assert.Equal("ACTIVITY_NOT_STARTED", error.Code);
    }

    [Fact]
    public async Task InspectingAWorkAreaChecksOutOnlyItsCheckedInStudents()
    {
        var scenario = new ApplicationScenario();
        var activity = scenario.Store.Activity;
        var cleaned = Add(scenario);
        var otherArea = Add(scenario);
        await scenario.Participation.AssignWorkAreaAsync(activity.Id, new([cleaned.Id], " Sân trước nhà ăn "), default);
        await scenario.Participation.AssignWorkAreaAsync(activity.Id, new([otherArea.Id], "Hội trường"), default);
        foreach (var registration in new[] { cleaned, otherArea })
            scenario.Store.Attendances.Add(new Attendance
            {
                RegistrationId = registration.Id, Status = AttendanceStatus.Present,
                CheckedInAt = activity.StartAt, CheckedInBy = Guid.NewGuid(), MarkedAt = activity.StartAt
            });
        scenario.Clock.Now = activity.StartAt.AddHours(2);

        var inspection = await scenario.Participation.InspectWorkAreaAsync(Guid.NewGuid(), activity.Id, new("Sân trước nhà ăn"), default);

        Assert.Equal(1, inspection.CheckedOutCount);
        Assert.Equal("Sân trước nhà ăn", cleaned.WorkArea);
        Assert.NotNull(scenario.Store.Attendances.Single(x => x.RegistrationId == cleaned.Id).CheckedOutAt);
        Assert.Null(scenario.Store.Attendances.Single(x => x.RegistrationId == otherArea.Id).CheckedOutAt);
        var missing = await Assert.ThrowsAsync<AppException>(() =>
            scenario.Participation.InspectWorkAreaAsync(Guid.NewGuid(), activity.Id, new("Thư viện"), default));
        Assert.Equal("WORK_AREA_NOT_FOUND", missing.Code);
    }

    [Fact]
    public async Task WithoutAThresholdTheProgressReportsNoPolicy()
    {
        var scenario = new ApplicationScenario();

        var progress = await scenario.Registrations.MyProgressAsync(scenario.Store.Student.UserId, default);

        Assert.Equal((CompletionStatus.NoPolicy, (int?)null), (progress.Status, progress.RequiredSessions));
        var error = await Assert.ThrowsAsync<AppException>(() =>
            scenario.Completion.IssueCertificateAsync(Guid.NewGuid(), scenario.Store.Student.Id, default));
        Assert.Equal("COMPLETION_POLICY_MISSING", error.Code);
    }

    [Theory]
    [InlineData(18)]
    [InlineData(0)]
    public async Task AReductionMustStayBelowTheStandardRequirement(int required)
    {
        var scenario = new ApplicationScenario(18);

        var error = await Assert.ThrowsAsync<AppException>(() => scenario.Completion.SetReductionAsync(Guid.NewGuid(),
            scenario.Store.Student.Id, new(required, "Giấy xác nhận DEMO"), default));

        Assert.Contains("requiredSessions", error.FieldErrors!.Keys);
    }

    [Fact]
    public async Task ReductionLowersTheRequirementAndTheCertificateFollowsItsLifecycle()
    {
        var scenario = new ApplicationScenario(18);
        var student = scenario.Store.Student;
        scenario.Store.Credits.Add(new SessionCreditEntry { StudentId = student.Id, Sessions = 12, SourceId = Guid.NewGuid() });

        var before = await scenario.Registrations.MyProgressAsync(student.UserId, default);
        Assert.Equal((CompletionStatus.InProgress, 6m), (before.Status, before.RemainingSessions));
        var notEnough = await Assert.ThrowsAsync<AppException>(() =>
            scenario.Completion.IssueCertificateAsync(Guid.NewGuid(), student.Id, default));
        Assert.Equal("NOT_ENOUGH_SESSIONS", notEnough.Code);

        var reduced = await scenario.Completion.SetReductionAsync(Guid.NewGuid(), student.Id, new(12, "Giấy xác nhận DEMO"), default);
        Assert.Equal((CompletionStatus.AwaitingCertificate, 12, 18, true), (reduced.Status, reduced.RequiredSessions!.Value,
            reduced.StandardRequiredSessions!.Value, reduced.IsReduced));

        var certificate = await scenario.Completion.IssueCertificateAsync(Guid.NewGuid(), student.Id, default);
        Assert.Equal((12m, 12), (certificate.TotalSessions, certificate.RequiredSessions));
        Assert.StartsWith("DEMO-LD-", certificate.Number);
        Assert.Equal(CompletionStatus.ReadyForPickup, (await scenario.Registrations.MyProgressAsync(student.UserId, default)).Status);

        var locked = await Assert.ThrowsAsync<AppException>(() => scenario.Completion.RemoveReductionAsync(Guid.NewGuid(), student.Id, default));
        Assert.Equal("REDUCTION_LOCKED", locked.Code);
        var duplicate = await Assert.ThrowsAsync<AppException>(() =>
            scenario.Completion.IssueCertificateAsync(Guid.NewGuid(), student.Id, default));
        Assert.Equal("CERTIFICATE_ALREADY_ISSUED", duplicate.Code);
        var early = await Assert.ThrowsAsync<AppException>(() =>
            scenario.Completion.CollectCertificateAsync(Guid.NewGuid(), certificate.Id, default));
        Assert.Equal("CERTIFICATE_NOT_READY", early.Code);

        scenario.Clock.Now = certificate.PickupFrom;
        var collected = await scenario.Completion.CollectCertificateAsync(Guid.NewGuid(), certificate.Id, default);
        Assert.Equal(certificate.PickupFrom, collected.CollectedAt);
        Assert.Equal(CompletionStatus.Collected, (await scenario.Registrations.MyProgressAsync(student.UserId, default)).Status);
    }

    private static LaborRegistration Add(ApplicationScenario scenario)
    {
        var registration = new LaborRegistration
        {
            ActivityId = scenario.Store.Activity.Id,
            StudentId = Guid.NewGuid(),
            RegisteredAt = scenario.Clock.Now
        };
        scenario.Store.Registrations.Add(registration);
        return registration;
    }

    private static ActivityInput Input(LaborActivity activity) =>
        new(activity.Title, activity.Description, activity.Location, activity.StartAt, activity.EndAt,
            activity.CreditSessions, activity.Capacity, activity.RegistrationDeadline, activity.EnrollmentMode,
            activity.EligibleFaculty, activity.EligibleClassName, activity.CompletionCriteria);
}
