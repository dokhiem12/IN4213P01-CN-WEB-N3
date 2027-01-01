using Microsoft.EntityFrameworkCore;
using StudentLabor.Application;
using StudentLabor.Application.Features.Activities;
using StudentLabor.Application.Features.Completion;
using StudentLabor.Application.Features.Registrations;
using StudentLabor.Domain;
using StudentLabor.Infrastructure.Persistence;
using Xunit;

namespace StudentLabor.Tests;

// Corrections on a real PostgreSQL database: undoing a rain record, revoking and reissuing a certificate,
// the one-leader-per-area index, the late-arrival filter and the dashboard awaiting-certificate count.
[Trait("Category", "Postgres")]
public sealed class CorrectionPostgresTests(PostgresTestDatabase database) : IClassFixture<PostgresTestDatabase>
{
    [Fact]
    public async Task DashboardLinksTrackUpcomingAndCreditedRegistrations()
    {
        var student = await database.CreateStudent();
        var activity = await database.CreateActivity();
        var registration = await Register(student.UserId, activity.Id);
        Task<Page<HistoryItem>> History(HistoryView view) => database.Use<RegistrationService, Page<HistoryItem>>(s =>
            s.MyHistoryAsync(student.UserId, null, 1, null, null, default, view));
        Task<Page<DashboardRegistration>> List(bool completed) => database.Use<RegistrationService, Page<DashboardRegistration>>(s =>
            s.DashboardRegistrationsAsync(completed, 1, default));

        Assert.Equal(registration.Id, Assert.Single((await History(HistoryView.Upcoming)).Items).Id);
        Assert.Equal(student.Id, Assert.Single(await Roster(activity.Id)).StudentId);
        Assert.Contains((await List(false)).Items, x => x.Id == registration.Id && x.StudentId == student.Id);
        Assert.Empty((await History(HistoryView.Completed)).Items);
        database.Clock.Now = activity.StartAt.AddMinutes(40);
        await Visit(activity, registration, activity.StartAt);
        await RecordRain(activity.Id);
        Assert.Empty((await History(HistoryView.Upcoming)).Items);
        foreach (var view in new[] { HistoryView.Participations, HistoryView.Completed, HistoryView.Credited })
            Assert.Equal(registration.Id, Assert.Single((await History(view)).Items).Id);
        Assert.Contains((await List(true)).Items, x => x.Id == registration.Id);
        await database.Use<ParticipationService, WeatherUndoDto>(s => s.UndoWeatherAsync(activity.Id, default));
        Assert.Empty((await History(HistoryView.Credited)).Items);
        Assert.DoesNotContain((await List(true)).Items, x => x.Id == registration.Id);
    }

    [Fact]
    public async Task RainUndoRemovesLedgerEntriesAndIsBlockedOnceACertificateExists()
    {
        var student = await database.CreateStudent();
        var activity = await database.CreateActivity();
        var registration = await Register(student.UserId, activity.Id);
        database.Clock.Now = activity.StartAt.AddMinutes(40);
        await Visit(activity, registration, activity.StartAt);
        await RecordRain(activity.Id);

        var undo = await database.Use<ParticipationService, WeatherUndoDto>(service => service.UndoWeatherAsync(activity.Id, default));

        Assert.Equal(1, undo.RemovedCount);
        Assert.Equal(0, await database.Use<LaborDbContext, int>(db => db.SessionCredits.CountAsync(x => x.StudentId == student.Id)));
        var row = Assert.Single(await Roster(activity.Id));
        Assert.Equal((RegistrationStatus.Registered, (DateTimeOffset?)null, (int?)null),
            (row.Status, row.CheckedOutAt, row.RecognizedSessions));
        var reopened = await database.Use<ActivityService, ActivityDto>(service => service.GetAsync(activity.Id, false, default));
        Assert.Equal(((WeatherCondition?)null, (DateTimeOffset?)null), (reopened.Weather, reopened.EndedEarlyAt));

        await RecordRain(activity.Id);
        await database.Use<CompletionService, LaborProgress>(service => service.SetReductionAsync(database.AdminId, student.Id,
            new(activity.CreditSessions, "Giấy xác nhận DEMO số 03"), default));
        await database.Use<CompletionService, CertificateDto>(service => service.IssueCertificateAsync(database.AdminId, student.Id, default));
        var locked = await Assert.ThrowsAsync<AppException>(() =>
            database.Use<ParticipationService, WeatherUndoDto>(service => service.UndoWeatherAsync(activity.Id, default)));
        Assert.Equal("WEATHER_UNDO_LOCKED", locked.Code);
    }

    [Fact]
    public async Task ARevokedCertificateFreesTheSlotForASingleReissueAndKeepsHistory()
    {
        var student = await database.CreateStudent();
        await Credit(student.Id, 18);
        var dashboard = await Dashboard();
        Assert.True(dashboard.AwaitingCertificateCount >= 1);
        var first = await database.Use<CompletionService, CertificateDto>(service => service.IssueCertificateAsync(database.AdminId, student.Id, default));
        Assert.Equal(dashboard.AwaitingCertificateCount - 1, (await Dashboard()).AwaitingCertificateCount);

        await database.Use<CompletionService, CertificateDto>(service => service.RevokeCertificateAsync(database.AdminId, first.Id,
            new("Sai họ tên DEMO"), default));
        var attempts = await Task.WhenAll(Enumerable.Range(0, 3).Select(async _ =>
        {
            try { return await database.Use<CompletionService, CertificateDto>(service =>
                service.IssueCertificateAsync(database.AdminId, student.Id, default)); }
            catch (AppException error) when (error.Code == "CERTIFICATE_ALREADY_ISSUED") { return null; }
        }));

        var second = Assert.Single(attempts, x => x is not null)!;
        Assert.EndsWith("-02", second.Number);
        Assert.Equal((2, 1), await database.Use<LaborDbContext, (int, int)>(async db =>
            (await db.Certificates.CountAsync(x => x.StudentId == student.Id),
             await db.Certificates.CountAsync(x => x.StudentId == student.Id && x.RevokedAt == null))));
        var print = await database.Use<CompletionService, CertificatePrintDto>(service => service.GetCertificateForPrintAsync(first.Id, default));
        Assert.Equal("Sai họ tên DEMO", print.Certificate.RevocationReason);
        var progress = await database.Use<CompletionService, LaborProgress>(service => service.ForStudentAsync(student.Id, default));
        Assert.Equal((CompletionStatus.ReadyForPickup, second.Id), (progress.Status, progress.Certificate!.Id));
    }

    [Fact]
    public async Task TheDatabaseAllowsOneLeaderPerAreaAndTheLateFilterOnlyListsLateArrivals()
    {
        var activity = await database.CreateActivity(capacity: 3);
        var first = await Register((await database.CreateStudent()).UserId, activity.Id);
        var second = await Register((await database.CreateStudent()).UserId, activity.Id);
        await database.Use<ParticipationService, WorkAreaDto>(service => service.AssignWorkAreaAsync(activity.Id,
            new([first.Id, second.Id], "Khu A DEMO"), default));
        await database.Use<ParticipationService, AreaLeaderDto>(service =>
            service.SetAreaLeaderAsync(activity.Id, first.Id, new(true), default));
        await database.Use<ParticipationService, AreaLeaderDto>(service =>
            service.SetAreaLeaderAsync(activity.Id, second.Id, new(true), default));

        var leaders = (await Roster(activity.Id)).Where(x => x.IsAreaLeader).Select(x => x.Id).ToArray();
        Assert.Equal([second.Id], leaders);
        await Assert.ThrowsAsync<DbUpdateException>(() => database.Use<LaborDbContext, int>(async db =>
        {
            var row = await db.Registrations.SingleAsync(x => x.Id == first.Id);
            row.IsAreaLeader = true;
            return await db.SaveChangesAsync();
        }));

        database.Clock.Now = activity.StartAt.AddHours(1);
        await Visit(activity, first, activity.StartAt.AddMinutes(5));
        await Visit(activity, second, activity.StartAt.AddMinutes(16));
        var late = await database.Use<RegistrationService, Page<ActivityRegistration>>(service =>
            service.ForActivityAsync(activity.Id, 1, default, lateOnly: true));
        Assert.Equal(second.Id, Assert.Single(late.Items).Id);
    }

    [Fact]
    public async Task TheSeedHasAReducedStudentAwaitingACertificateAfterARainEndedActivity()
    {
        var studentId = await database.Use<LaborDbContext, Guid>(db =>
            db.Students.Where(x => x.StudentCode == "DEMO003").Select(x => x.Id).SingleAsync());

        var progress = await database.Use<CompletionService, LaborProgress>(service => service.ForStudentAsync(studentId, default));
        var history = await database.Use<CompletionService, IReadOnlyList<ReductionDecisionDto>>(service =>
            service.ReductionHistoryAsync(studentId, default));
        var rained = await database.Use<LaborDbContext, int>(db => db.Results.CountAsync(x => x.ByWeather &&
            db.Registrations.Any(r => r.Id == x.RegistrationId && r.StudentId == studentId)));

        Assert.Equal((CompletionStatus.AwaitingCertificate, true, (int?)5, 5m),
            (progress.Status, progress.IsReduced, progress.RequiredSessions, progress.TotalRecognizedSessions));
        Assert.Equal(ReductionAction.Set, Assert.Single(history).Action);
        Assert.Equal(1, rained);
    }

    private Task<WeatherDto> RecordRain(Guid activityId) =>
        database.Use<ParticipationService, WeatherDto>(service => service.RecordWeatherAsync(database.AdminId, activityId,
            new(WeatherCondition.HeavyRain, null), default));

    private Task<int> Credit(Guid studentId, int sessions) => database.Use<LaborDbContext, int>(db =>
    {
        db.SessionCredits.Add(new SessionCreditEntry
        {
            StudentId = studentId, Sessions = sessions, SourceKind = CreditSourceKind.ActivityResult, SourceId = Guid.NewGuid(),
            RecordedBy = database.AdminId, RecordedAt = database.Clock.Now
        });
        return db.SaveChangesAsync();
    });

    private Task<AdminDashboard> Dashboard() =>
        database.Use<RegistrationService, AdminDashboard>(service => service.AdminDashboardAsync(default));

    private Task<RegistrationDto> Register(Guid userId, Guid activityId) =>
        database.Use<RegistrationService, RegistrationDto>(service => service.RegisterAsync(userId, activityId, default));

    private Task<AttendanceDto> Visit(ActivityDto activity, RegistrationDto registration, DateTimeOffset at) =>
        database.Use<ParticipationService, AttendanceDto>(service => service.RecordVisitAsync(database.AdminId,
            activity.Id, registration.Id, new(AttendanceVisitKind.CheckIn, at), default));

    private async Task<IReadOnlyList<ActivityRegistration>> Roster(Guid activityId) =>
        (await database.Use<RegistrationService, Page<ActivityRegistration>>(service =>
            service.ForActivityAsync(activityId, 1, default))).Items;
}
