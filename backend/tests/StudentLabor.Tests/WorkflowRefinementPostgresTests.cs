using StudentLabor.Application.Features.Activities;
using StudentLabor.Application.Features.Registrations;
using StudentLabor.Domain;
using Xunit;

namespace StudentLabor.Tests;

[Trait("Category", "Postgres")]
public sealed class WorkflowRefinementPostgresTests(PostgresTestDatabase database) : IClassFixture<PostgresTestDatabase>
{
    [Fact]
    public async Task BulkAbsenceLetsTheOrganizerCloseAnActivityWithNoShows()
    {
        var present = await database.CreateStudent();
        var noShow = await database.CreateStudent();
        var activity = await database.CreateActivity();
        var kept = await Register(present.UserId, activity.Id);
        var missing = await Register(noShow.UserId, activity.Id);
        await database.Use<ActivityService, ActivityDto>(service => service.TransitionAsync(activity.Id, ActivityStatus.Closed, default));

        database.Clock.Now = activity.EndAt;
        await database.Use<ParticipationService, AttendanceDto>(service => service.RecordVisitAsync(database.AdminId,
            activity.Id, kept.Id, new(AttendanceVisitKind.CheckIn, activity.StartAt), default));
        var awaiting = await Dashboard();
        var ended = await database.Use<ActivityService, ActivityDto>(service => service.GetAsync(activity.Id, false, default));
        Assert.Equal(ActivityPhase.AwaitingResults, ended.Phase);
        Assert.True(awaiting.AwaitingResultsCount >= 1);

        var marked = await database.Use<ParticipationService, BulkAbsenceDto>(service =>
            service.MarkUnrecordedAbsentAsync(database.AdminId, activity.Id, default));
        Assert.Equal(1, marked.MarkedCount);
        var again = await database.Use<ParticipationService, BulkAbsenceDto>(service =>
            service.MarkUnrecordedAbsentAsync(database.AdminId, activity.Id, default));
        Assert.Equal(0, again.MarkedCount);

        var rows = (await database.Use<RegistrationService, StudentLabor.Application.Page<ActivityRegistration>>(service =>
            service.ForActivityAsync(activity.Id, 1, default))).Items;
        Assert.Equal(RegistrationStatus.Absent, Assert.Single(rows, x => x.Id == missing.Id).Status);
        Assert.Equal(AttendanceStatus.Absent, rows.Single(x => x.Id == missing.Id).Attendance);
        Assert.Equal(RegistrationStatus.Registered, rows.Single(x => x.Id == kept.Id).Status);

        await database.Use<ParticipationService, ResultDto>(service =>
            service.ConfirmAsync(database.AdminId, activity.Id, kept.Id, default));
        var completed = await database.Use<ActivityService, ActivityDto>(service =>
            service.TransitionAsync(activity.Id, ActivityStatus.Completed, default));
        Assert.Equal(ActivityPhase.Completed, completed.Phase);
        Assert.Equal(awaiting.AwaitingResultsCount - 1, (await Dashboard()).AwaitingResultsCount);
    }

    [Fact]
    public async Task RemovedStudentSeesTheReasonAndCannotRejoinButOthersCanTakeTheSlot()
    {
        var removedStudent = await database.CreateStudent();
        var other = await database.CreateStudent();
        var activity = await database.CreateActivity(capacity: 1);
        var registration = await Register(removedStudent.UserId, activity.Id);

        var removed = await database.Use<RegistrationService, RegistrationDto>(service => service.RemoveAsync(
            database.AdminId, activity.Id, registration.Id, new("Không đủ điều kiện DEMO"), default));
        Assert.Equal(1, removed.RemainingSlots);

        var history = await database.Use<RegistrationService, StudentLabor.Application.Page<HistoryItem>>(service =>
            service.MyHistoryAsync(removedStudent.UserId, null, 1, null, null, default));
        var row = Assert.Single(history.Items);
        Assert.Equal(RegistrationStatus.Cancelled, row.Status);
        Assert.Equal("Không đủ điều kiện DEMO", row.RemovalReason);
        Assert.False(row.CanCancel);

        var blocked = await Assert.ThrowsAsync<StudentLabor.Application.AppException>(() => Register(removedStudent.UserId, activity.Id));
        Assert.Equal("REMOVED_BY_ORGANIZER", blocked.Code);
        await Register(other.UserId, activity.Id);
        Assert.Equal(2, await database.Registrations(activity.Id));
    }

    [Fact]
    public async Task ResetDeletesTheStoredAttendanceSoTheRegistrationIsUnrecordedAgain()
    {
        var student = await database.CreateStudent();
        var activity = await database.CreateActivity();
        var registration = await Register(student.UserId, activity.Id);
        database.Clock.Now = activity.EndAt;
        await database.Use<ParticipationService, AttendanceDto>(service =>
            service.MarkAsync(database.AdminId, activity.Id, registration.Id, AttendanceStatus.Absent, default));

        await database.Use<ParticipationService, AttendanceDto?>(service =>
            service.ResetAsync(database.AdminId, activity.Id, registration.Id, new(null), default));

        var row = Assert.Single((await database.Use<RegistrationService, StudentLabor.Application.Page<ActivityRegistration>>(
            service => service.ForActivityAsync(activity.Id, 1, default))).Items);
        Assert.Equal(RegistrationStatus.Registered, row.Status);
        Assert.Null(row.Attendance);
        var marked = await database.Use<ParticipationService, BulkAbsenceDto>(service =>
            service.MarkUnrecordedAbsentAsync(database.AdminId, activity.Id, default));
        Assert.Equal(1, marked.MarkedCount);
    }

    [Fact]
    public async Task RestoredStudentKeepsRemovalHistoryAndCanRejoinAfterSelfCancellation()
    {
        var student = await database.CreateStudent();
        var activity = await database.CreateActivity();
        var original = await Register(student.UserId, activity.Id);
        await database.Use<RegistrationService, RegistrationDto>(service => service.RemoveAsync(
            database.AdminId, activity.Id, original.Id, new("Nhầm danh sách DEMO"), default));

        var restored = await database.Use<RegistrationService, RegistrationDto>(service =>
            service.RestoreAsync(database.AdminId, activity.Id, original.Id, default));
        var history = (await database.Use<RegistrationService, StudentLabor.Application.Page<HistoryItem>>(service =>
            service.MyHistoryAsync(student.UserId, null, 1, null, null, default))).Items;
        Assert.Equal(2, history.Count);
        Assert.Equal("Nhầm danh sách DEMO", history.Single(x => x.Id == original.Id).RemovalReason);
        Assert.True(history.Single(x => x.Id == restored.Id).IsAssigned);

        await database.Use<RegistrationService, RegistrationDto>(service =>
            service.CancelAsync(student.UserId, activity.Id, restored.Id, default));
        var rejoined = await Register(student.UserId, activity.Id);
        Assert.Equal(RegistrationStatus.Registered, rejoined.Status);
        Assert.Equal(3, await database.Registrations(activity.Id));
    }

    private Task<RegistrationDto> Register(Guid userId, Guid activityId) =>
        database.Use<RegistrationService, RegistrationDto>(service => service.RegisterAsync(userId, activityId, default));

    private Task<AdminDashboard> Dashboard() =>
        database.Use<RegistrationService, AdminDashboard>(service => service.AdminDashboardAsync(default));
}
