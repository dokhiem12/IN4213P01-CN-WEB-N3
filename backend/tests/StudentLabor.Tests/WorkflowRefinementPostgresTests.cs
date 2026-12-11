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
        Assert.Equal(ActivityPhase.AwaitingResults, Assert.Single(awaiting.RecentActivities, x => x.Id == activity.Id).Phase);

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

    private Task<RegistrationDto> Register(Guid userId, Guid activityId) =>
        database.Use<RegistrationService, RegistrationDto>(service => service.RegisterAsync(userId, activityId, default));

    private Task<AdminDashboard> Dashboard() =>
        database.Use<RegistrationService, AdminDashboard>(service => service.AdminDashboardAsync(default));
}
