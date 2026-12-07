using StudentLabor.Application;
using StudentLabor.Application.Features.Activities;
using StudentLabor.Application.Features.Registrations;
using StudentLabor.Domain;
using StudentLabor.Infrastructure.Persistence;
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

    [Fact]
    public async Task MissingCheckInCanBeRecordedWithActualTimeAfterCheckOut()
    {
        var student = await database.CreateStudent();
        var activity = await database.CreateActivity();
        var registration = await database.Use<RegistrationService, RegistrationDto>(service =>
            service.RegisterAsync(student.UserId, activity.Id, default));
        database.Clock.Now = activity.EndAt;
        var checkout = await RecordVisit(activity.Id, registration.Id, AttendanceVisitKind.CheckOut);
        Assert.Null(checkout.CheckedInAt);
        Assert.Equal(activity.EndAt, checkout.CheckedOutAt);

        database.Clock.Now = activity.EndAt.AddMinutes(5);
        var misordered = await Assert.ThrowsAsync<AppException>(() =>
            RecordVisit(activity.Id, registration.Id, AttendanceVisitKind.CheckIn, database.Clock.Now));
        Assert.Contains("occurredAt", misordered.FieldErrors!.Keys);
        var lateArrival = activity.StartAt.AddMinutes(10);
        var visit = await RecordVisit(activity.Id, registration.Id, AttendanceVisitKind.CheckIn, lateArrival);
        Assert.Equal(lateArrival, visit.CheckedInAt);
        Assert.Equal(activity.EndAt, visit.CheckedOutAt);
        Assert.Equal(visit, await RecordVisit(activity.Id, registration.Id, AttendanceVisitKind.CheckIn));
        var stored = await database.Use<LaborDbContext, Attendance>(async db => (await db.Attendances.FindAsync(registration.Id))!);
        Assert.Equal(database.AdminId, stored.CheckedInBy);
        Assert.Equal(database.AdminId, stored.CheckedOutBy);

        await database.Use<ActivityService, ActivityDto>(service => service.TransitionAsync(activity.Id, ActivityStatus.Closed, default));
        var complete = await Confirm(activity.Id, registration.Id);
        Assert.Equal(activity.CreditSessions, complete.RecognizedSessions);
        var locked = await Assert.ThrowsAsync<AppException>(() =>
            RecordVisit(activity.Id, registration.Id, AttendanceVisitKind.CheckIn, activity.StartAt));
        Assert.Equal("ATTENDANCE_LOCKED", locked.Code);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(0.5)]
    public async Task PartialOrZeroCreditNeedsReasonAndIsAppliedOnlyOnce(double amount)
    {
        var sessions = (decimal)amount;
        var student = await database.CreateStudent();
        var activity = await database.CreateActivity();
        var registration = await database.Use<RegistrationService, RegistrationDto>(service =>
            service.RegisterAsync(student.UserId, activity.Id, default));
        database.Clock.Now = activity.EndAt;
        await RecordVisit(activity.Id, registration.Id, AttendanceVisitKind.CheckIn, activity.StartAt);
        await database.Use<ActivityService, ActivityDto>(service => service.TransitionAsync(activity.Id, ActivityStatus.Closed, default));

        var missingReason = await Assert.ThrowsAsync<AppException>(() => Confirm(activity.Id, registration.Id, new(sessions, " ")));
        Assert.Contains("reason", missingReason.FieldErrors!.Keys);
        var overLimit = await Assert.ThrowsAsync<AppException>(() => Confirm(activity.Id, registration.Id, new(3m, "TEST DEMO")));
        Assert.Contains("recognizedSessions", overLimit.FieldErrors!.Keys);
        var input = new LaborResultInput(sessions, "Phần việc đã được kiểm tra trực tiếp DEMO.");
        var result = await Confirm(activity.Id, registration.Id, input);
        Assert.Equal(sessions, result.RecognizedSessions);
        Assert.Equal(input.Reason, result.Reason);
        Assert.Equal(result, await Confirm(activity.Id, registration.Id, input));
        var conflict = await Assert.ThrowsAsync<AppException>(() => Confirm(activity.Id, registration.Id, new(1m, input.Reason)));
        Assert.Equal("RESULT_ALREADY_CONFIRMED", conflict.Code);
        var progress = await database.Use<RegistrationService, LaborProgress>(service => service.MyProgressAsync(student.UserId, default));
        Assert.Equal(sessions, progress.TotalRecognizedSessions);
        Assert.Equal(18m - sessions, progress.RemainingSessions);
        Assert.Equal(sessions > 0 ? 1 : 0, progress.CompletedCount);
    }

    private Task<AttendanceDto> Mark(Guid activity, Guid registration, AttendanceStatus status) =>
        database.Use<ParticipationService, AttendanceDto>(service =>
            service.MarkAsync(database.AdminId, activity, registration, status, default));

    private Task<AttendanceDto> RecordVisit(Guid activity, Guid registration, AttendanceVisitKind kind,
        DateTimeOffset? occurredAt = null) =>
        database.Use<ParticipationService, AttendanceDto>(service =>
            service.RecordVisitAsync(database.AdminId, activity, registration, new(kind, occurredAt), default));

    private Task<ResultDto> Confirm(Guid activity, Guid registration, LaborResultInput? input = null) =>
        database.Use<ParticipationService, ResultDto>(service =>
            service.ConfirmAsync(database.AdminId, activity, registration, default, input));
}
