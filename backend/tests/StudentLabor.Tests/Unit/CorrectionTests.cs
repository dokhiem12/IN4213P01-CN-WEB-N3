using StudentLabor.Application;
using StudentLabor.Application.Features.Activities;
using StudentLabor.Application.Features.Registrations;
using StudentLabor.Domain;
using Xunit;

namespace StudentLabor.Tests.Unit;

// Unit coverage for correcting mistakes (rain undo, certificate revocation), reduction history,
// area leaders and the configurable reserved schedule window.
public sealed class CorrectionTests
{
    private static readonly TimeSpan Vietnam = TimeSpan.FromHours(7);

    [Fact]
    public async Task UndoingRainRemovesOnlyItsCreditsAndRestoresThePlannedEnd()
    {
        var scenario = new ApplicationScenario();
        var activity = scenario.Store.Activity;
        var rained = Present(scenario);
        var manual = Present(scenario);
        scenario.Clock.Now = activity.StartAt.AddMinutes(30);
        // A result confirmed before the rain record is not touched by the undo.
        scenario.Store.Results.Add(new LaborResult { RegistrationId = manual.Id, RecognizedSessions = 1, RecognitionReason = "DEMO" });
        manual.Status = RegistrationStatus.Completed;
        await scenario.Participation.RecordWeatherAsync(Guid.NewGuid(), activity.Id, new(WeatherCondition.HeavyRain, null), default);
        Assert.Single(scenario.Store.Credits);

        var undo = await scenario.Participation.UndoWeatherAsync(activity.Id, default);

        Assert.Equal(1, undo.RemovedCount);
        Assert.Empty(scenario.Store.Credits);
        Assert.Equal(manual.Id, Assert.Single(scenario.Store.Results).RegistrationId);
        Assert.Equal(RegistrationStatus.Registered, rained.Status);
        Assert.Null(scenario.Store.Attendances.Single(x => x.RegistrationId == rained.Id).CheckedOutAt);
        Assert.Equal((null, null), (activity.Weather, activity.EndedEarlyAt));
        Assert.Equal(ActivityPhase.InProgress, activity.PhaseAt(scenario.Clock.Now));

        // Rain can be recorded again after the undo.
        var again = await scenario.Participation.RecordWeatherAsync(Guid.NewGuid(), activity.Id, new(WeatherCondition.LightRain, null), default);
        Assert.Equal(1, again.ConfirmedCount);
    }

    [Fact]
    public async Task RainUndoIsBlockedByAnActiveCertificateAndAfterFinalizing()
    {
        var scenario = new ApplicationScenario();
        var activity = scenario.Store.Activity;
        var rained = Present(scenario);
        scenario.Clock.Now = activity.StartAt.AddMinutes(30);
        await scenario.Participation.RecordWeatherAsync(Guid.NewGuid(), activity.Id, new(WeatherCondition.HeavyRain, null), default);
        scenario.Store.Certificates.Add(new CompletionCertificate { StudentId = rained.StudentId, Number = "DEMO" });

        var locked = await Assert.ThrowsAsync<AppException>(() => scenario.Participation.UndoWeatherAsync(activity.Id, default));
        Assert.Equal("WEATHER_UNDO_LOCKED", locked.Code);

        scenario.Store.Certificates.Clear();
        activity.Status = ActivityStatus.Completed;
        var finalized = await Assert.ThrowsAsync<AppException>(() => scenario.Participation.UndoWeatherAsync(activity.Id, default));
        Assert.Equal("RESULTS_LOCKED", finalized.Code);
    }

    [Fact]
    public async Task OnlyOneStudentLeadsAnAreaAndLeavingTheAreaClearsTheRole()
    {
        var scenario = new ApplicationScenario();
        var activity = scenario.Store.Activity;
        var first = Add(scenario);
        var second = Add(scenario);
        var noArea = Add(scenario);
        await scenario.Participation.AssignWorkAreaAsync(activity.Id, new([first.Id, second.Id], "Sân DEMO"), default);

        await scenario.Participation.SetAreaLeaderAsync(activity.Id, first.Id, new(true), default);
        await scenario.Participation.SetAreaLeaderAsync(activity.Id, second.Id, new(true), default);
        Assert.Equal((false, true), (first.IsAreaLeader, second.IsAreaLeader));

        await scenario.Participation.AssignWorkAreaAsync(activity.Id, new([second.Id], "Hội trường DEMO"), default);
        Assert.False(second.IsAreaLeader);
        var missing = await Assert.ThrowsAsync<AppException>(() =>
            scenario.Participation.SetAreaLeaderAsync(activity.Id, noArea.Id, new(true), default));
        Assert.Equal("WORK_AREA_REQUIRED", missing.Code);
    }

    [Fact]
    public async Task ReductionDecisionsAreKeptAsHistory()
    {
        var scenario = new ApplicationScenario(18);
        var student = scenario.Store.Student;
        var admin = Guid.NewGuid();

        await scenario.Completion.SetReductionAsync(admin, student.Id, new(12, "Giấy DEMO 01"), default);
        scenario.Clock.Now = scenario.Clock.Now.AddDays(1);
        await scenario.Completion.SetReductionAsync(admin, student.Id, new(10, "Giấy DEMO 02"), default);
        scenario.Clock.Now = scenario.Clock.Now.AddDays(1);
        await scenario.Completion.RemoveReductionAsync(admin, student.Id, default);

        var history = await scenario.Completion.ReductionHistoryAsync(student.Id, default);
        Assert.Collection(history,
            x => Assert.Equal((ReductionAction.Removed, (int?)null, (string?)null), (x.Action, x.RequiredSessions, x.EvidenceReference)),
            x => Assert.Equal((ReductionAction.Set, (int?)10, "Giấy DEMO 02"), (x.Action, x.RequiredSessions, x.EvidenceReference)),
            x => Assert.Equal((ReductionAction.Set, (int?)12, "Giấy DEMO 01"), (x.Action, x.RequiredSessions, x.EvidenceReference)));
        Assert.Empty(scenario.Store.Reductions);
    }

    [Fact]
    public async Task ARevokedCertificateCanBeReissuedWithTheNextNumber()
    {
        var scenario = new ApplicationScenario(18);
        var student = scenario.Store.Student;
        scenario.Store.Credits.Add(new SessionCreditEntry { StudentId = student.Id, Sessions = 18, SourceId = Guid.NewGuid() });
        var first = await scenario.Completion.IssueCertificateAsync(Guid.NewGuid(), student.Id, default);

        var missingReason = await Assert.ThrowsAsync<AppException>(() =>
            scenario.Completion.RevokeCertificateAsync(Guid.NewGuid(), first.Id, new(" "), default));
        Assert.Contains("reason", missingReason.FieldErrors!.Keys);
        var revoked = await scenario.Completion.RevokeCertificateAsync(Guid.NewGuid(), first.Id, new("Cấp nhầm DEMO"), default);
        Assert.NotNull(revoked.RevokedAt);
        Assert.Equal(CompletionStatus.AwaitingCertificate, (await scenario.Registrations.MyProgressAsync(student.UserId, default)).Status);
        var collectRevoked = await Assert.ThrowsAsync<AppException>(() =>
            scenario.Completion.CollectCertificateAsync(Guid.NewGuid(), first.Id, default));
        Assert.Equal("CERTIFICATE_REVOKED", collectRevoked.Code);

        var second = await scenario.Completion.IssueCertificateAsync(Guid.NewGuid(), student.Id, default);
        Assert.EndsWith("-01", first.Number);
        Assert.EndsWith("-02", second.Number);

        scenario.Clock.Now = second.PickupFrom;
        await scenario.Completion.CollectCertificateAsync(Guid.NewGuid(), second.Id, default);
        var collected = await Assert.ThrowsAsync<AppException>(() =>
            scenario.Completion.RevokeCertificateAsync(Guid.NewGuid(), second.Id, new("Cấp nhầm DEMO"), default));
        Assert.Equal("CERTIFICATE_COLLECTED", collected.Code);
    }

    [Fact]
    public async Task TheReservedWindowFollowsConfigurationAndCanBeDisabled()
    {
        var sundayMorning = new DateTimeOffset(2030, 1, 6, 8, 0, 0, Vietnam);
        var saturdayAfternoon = new DateTimeOffset(2030, 1, 5, 14, 0, 0, Vietnam);
        var sunday = new ApplicationScenario();
        var sundayService = new ActivityService(sunday.Store, sunday.Store, sunday.Clock,
            new LaborSchedulePolicy(DayOfWeek.Sunday, new(7, 0), new(11, 0)));
        var disabled = new ActivityService(sunday.Store, sunday.Store, sunday.Clock,
            new LaborSchedulePolicy(null, new(13, 0), new(17, 0)));

        var error = await Assert.ThrowsAsync<AppException>(() => sundayService.CreateAsync(Guid.NewGuid(),
            Input(sunday.Store.Activity, sundayMorning), default));
        Assert.Contains("Chủ nhật 07:00–11:00", error.FieldErrors!["startAt"][0]);
        Assert.True(new LaborSchedulePolicy(null, new(13, 0), new(17, 0)).Overlaps(saturdayAfternoon, saturdayAfternoon.AddHours(1)) is false);
        sunday.Store.AddedActivities.Clear();
        await disabled.CreateAsync(Guid.NewGuid(), Input(sunday.Store.Activity, saturdayAfternoon), default);
        Assert.Single(sunday.Store.AddedActivities);
    }

    private static LaborRegistration Present(ApplicationScenario scenario)
    {
        var registration = Add(scenario);
        scenario.Store.Attendances.Add(new Attendance
        {
            RegistrationId = registration.Id, Status = AttendanceStatus.Present,
            CheckedInAt = scenario.Store.Activity.StartAt, CheckedInBy = Guid.NewGuid(), MarkedAt = scenario.Store.Activity.StartAt
        });
        return registration;
    }

    private static LaborRegistration Add(ApplicationScenario scenario)
    {
        var registration = new LaborRegistration
        {
            ActivityId = scenario.Store.Activity.Id, StudentId = Guid.NewGuid(), RegisteredAt = scenario.Clock.Now
        };
        scenario.Store.Registrations.Add(registration);
        return registration;
    }

    private static ActivityInput Input(LaborActivity activity, DateTimeOffset start) =>
        new(activity.Title, activity.Description, activity.Location, start, start.AddHours(2),
            activity.CreditSessions, activity.Capacity);
}
