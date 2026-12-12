using Microsoft.EntityFrameworkCore;
using StudentLabor.Application;
using StudentLabor.Application.Features.Activities;
using StudentLabor.Application.Features.Completion;
using StudentLabor.Application.Features.Registrations;
using StudentLabor.Domain;
using StudentLabor.Infrastructure.Persistence;
using Xunit;

namespace StudentLabor.Tests;

// Rules from the current labor process on a real PostgreSQL database: rain handling, work-area inspection,
// late check-in, reduced requirement and the paper completion certificate.
[Trait("Category", "Postgres")]
public sealed class ProcessAlignmentPostgresTests(PostgresTestDatabase database) : IClassFixture<PostgresTestDatabase>
{
    [Fact]
    public async Task HeavyRainCreditsPresentStudentsEndsEarlyAndTheActivityCanBeFinalized()
    {
        var activity = await database.CreateActivity();
        var present = await Register((await database.CreateStudent()).UserId, activity.Id);
        var noShow = await Register((await database.CreateStudent()).UserId, activity.Id);
        database.Clock.Now = activity.StartAt.AddMinutes(30);
        await Visit(activity, present, activity.StartAt.AddMinutes(5));

        var rain = await database.Use<ParticipationService, WeatherDto>(service => service.RecordWeatherAsync(database.AdminId,
            activity.Id, new(WeatherCondition.HeavyRain, "DEMO"), default));
        var absent = await database.Use<ParticipationService, BulkAbsenceDto>(service =>
            service.MarkUnrecordedAbsentAsync(database.AdminId, activity.Id, default));
        var completed = await database.Use<ActivityService, ActivityDto>(service =>
            service.TransitionAsync(activity.Id, ActivityStatus.Completed, default));

        Assert.Equal((1, database.Clock.Now), (rain.ConfirmedCount, rain.EndedEarlyAt!.Value));
        Assert.Equal(1, absent.MarkedCount);
        Assert.Equal((ActivityStatus.Completed, WeatherCondition.HeavyRain), (completed.Status, completed.Weather!.Value));
        var rows = await Roster(activity.Id);
        var credited = rows.Single(x => x.Id == present.Id);
        Assert.Equal(activity.CreditSessions, (int?)credited.RecognizedSessions);
        Assert.Equal(database.Clock.Now, credited.CheckedOutAt);
        Assert.StartsWith("Mưa lớn", credited.RecognitionReason);
        Assert.Equal(RegistrationStatus.Absent, rows.Single(x => x.Id == noShow.Id).Status);
        Assert.Equal(1, await database.Use<LaborDbContext, int>(db => db.SessionCredits.CountAsync(x => x.SourceId == present.Id)));
    }

    [Fact]
    public async Task WorkAreaInspectionChecksOutTheAreaAndLateArrivalsAreFlagged()
    {
        var activity = await database.CreateActivity();
        var onTime = await Register((await database.CreateStudent()).UserId, activity.Id);
        var late = await Register((await database.CreateStudent()).UserId, activity.Id);
        await database.Use<ParticipationService, WorkAreaDto>(service => service.AssignWorkAreaAsync(activity.Id,
            new([onTime.Id, late.Id], "Sân trước nhà ăn DEMO"), default));
        database.Clock.Now = activity.StartAt.AddHours(1);
        await Visit(activity, onTime, activity.StartAt.AddMinutes(10));
        await Visit(activity, late, activity.StartAt.AddMinutes(25));

        var inspection = await database.Use<ParticipationService, InspectionDto>(service =>
            service.InspectWorkAreaAsync(database.AdminId, activity.Id, new("Sân trước nhà ăn DEMO"), default));

        Assert.Equal(2, inspection.CheckedOutCount);
        var rows = await Roster(activity.Id);
        Assert.All(rows, row => Assert.Equal(("Sân trước nhà ăn DEMO", database.Clock.Now),
            (row.WorkArea, row.CheckedOutAt!.Value)));
        Assert.False(rows.Single(x => x.Id == onTime.Id).IsLate);
        Assert.True(rows.Single(x => x.Id == late.Id).IsLate);
    }

    [Fact]
    public async Task ReducedStudentGetsOneCertificateEvenWhenIssuedConcurrently()
    {
        var student = await database.CreateStudent();
        var activity = await database.CreateActivity();
        var registration = await Register(student.UserId, activity.Id);
        database.Clock.Now = activity.EndAt;
        await Visit(activity, registration, activity.StartAt);
        await database.Use<ParticipationService, ResultDto>(service =>
            service.ConfirmAsync(database.AdminId, activity.Id, registration.Id, default));
        await database.Use<CompletionService, LaborProgress>(service => service.SetReductionAsync(database.AdminId, student.Id,
            new(activity.CreditSessions, "Giấy xác nhận DEMO số 01"), default));

        var attempts = await Task.WhenAll(Enumerable.Range(0, 4).Select(async _ =>
        {
            try { return await database.Use<CompletionService, CertificateDto>(service =>
                service.IssueCertificateAsync(database.AdminId, student.Id, default)); }
            catch (AppException error) when (error.Code == "CERTIFICATE_ALREADY_ISSUED") { return null; }
        }));

        var issued = Assert.Single(attempts, x => x is not null)!;
        Assert.Equal(1, await database.Use<LaborDbContext, int>(db => db.Certificates.CountAsync(x => x.StudentId == student.Id)));
        var ready = await database.Use<CompletionService, Page<CompletionRow>>(service =>
            service.ListAsync(CompletionFilter.ReadyForPickup, 1, default));
        Assert.Contains(ready.Items, row => row.StudentId == student.Id && row.IsReduced && row.Certificate!.Id == issued.Id);

        database.Clock.Now = issued.PickupFrom;
        await database.Use<CompletionService, CertificateDto>(service => service.CollectCertificateAsync(database.AdminId, issued.Id, default));
        var progress = await database.Use<CompletionService, LaborProgress>(service => service.ForStudentAsync(student.Id, default));
        Assert.Equal((CompletionStatus.Collected, activity.CreditSessions), (progress.Status, progress.RequiredSessions));
    }

    [Fact]
    public async Task EligibleListUsesTheLedgerTotalAndTheReducedRequirement()
    {
        var student = await database.CreateStudent();
        await database.Use<LaborDbContext, int>(db =>
        {
            db.SessionCredits.Add(new SessionCreditEntry
            {
                StudentId = student.Id, Sessions = 5, SourceKind = CreditSourceKind.ActivityResult, SourceId = Guid.NewGuid(),
                RecordedBy = database.AdminId, RecordedAt = database.Clock.Now
            });
            return db.SaveChangesAsync();
        });

        Assert.DoesNotContain((await Eligible()).Items, row => row.StudentId == student.Id);
        await database.Use<CompletionService, LaborProgress>(service =>
            service.SetReductionAsync(database.AdminId, student.Id, new(5, "Giấy xác nhận DEMO số 02"), default));
        Assert.Contains((await Eligible()).Items, row => row.StudentId == student.Id && row.RequiredSessions == 5);
    }

    private Task<Page<CompletionRow>> Eligible() =>
        database.Use<CompletionService, Page<CompletionRow>>(service => service.ListAsync(CompletionFilter.AwaitingCertificate, 1, default));

    private Task<RegistrationDto> Register(Guid userId, Guid activityId) =>
        database.Use<RegistrationService, RegistrationDto>(service => service.RegisterAsync(userId, activityId, default));

    private Task<AttendanceDto> Visit(ActivityDto activity, RegistrationDto registration, DateTimeOffset at) =>
        database.Use<ParticipationService, AttendanceDto>(service => service.RecordVisitAsync(database.AdminId,
            activity.Id, registration.Id, new(AttendanceVisitKind.CheckIn, at), default));

    private async Task<IReadOnlyList<ActivityRegistration>> Roster(Guid activityId) =>
        (await database.Use<RegistrationService, Page<ActivityRegistration>>(service =>
            service.ForActivityAsync(activityId, 1, default))).Items;
}
