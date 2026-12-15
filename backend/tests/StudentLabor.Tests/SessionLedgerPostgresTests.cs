using Microsoft.EntityFrameworkCore;
using StudentLabor.Application.Features.Activities;
using StudentLabor.Application.Features.Registrations;
using StudentLabor.Domain;
using StudentLabor.Infrastructure.Persistence;
using Xunit;

namespace StudentLabor.Tests;

[Trait("Category", "Postgres")]
public sealed class SessionLedgerPostgresTests(PostgresTestDatabase database) : IClassFixture<PostgresTestDatabase>
{
    [Fact]
    public async Task EveryConfirmationWritesExactlyOneLedgerEntryAndTotalsComeFromTheLedger()
    {
        var single = await database.CreateStudent();
        var bulk = await database.CreateStudent();
        var activity = await database.CreateActivity();
        var first = await Register(single.UserId, activity.Id);
        var second = await Register(bulk.UserId, activity.Id);
        await database.Use<ActivityService, ActivityDto>(service => service.TransitionAsync(activity.Id, ActivityStatus.Closed, default));
        database.Clock.Now = activity.EndAt;
        foreach (var registration in new[] { first, second })
            await database.Use<ParticipationService, AttendanceDto>(service => service.RecordVisitAsync(database.AdminId,
                activity.Id, registration.Id, new(AttendanceVisitKind.CheckIn, activity.StartAt), default));

        var input = new LaborResultInput(0.5m, "Hoàn thành một phần DEMO");
        await database.Use<ParticipationService, ResultDto>(service => service.ConfirmAsync(database.AdminId, activity.Id, first.Id, default, input));
        await database.Use<ParticipationService, ResultDto>(service => service.ConfirmAsync(database.AdminId, activity.Id, first.Id, default, input));
        await database.Use<ParticipationService, BulkConfirmDto>(service => service.ConfirmPresentAsync(database.AdminId, activity.Id, default));
        await database.Use<ParticipationService, BulkConfirmDto>(service => service.ConfirmPresentAsync(database.AdminId, activity.Id, default));

        var entries = await database.Use<LaborDbContext, List<SessionCreditEntry>>(db => db.SessionCredits
            .Where(x => x.StudentId == single.Id || x.StudentId == bulk.Id).OrderBy(x => x.Sessions).ToListAsync());
        Assert.Collection(entries,
            entry => Assert.Equal((single.Id, 0.5m, first.Id), (entry.StudentId, entry.Sessions, entry.SourceId)),
            entry => Assert.Equal((bulk.Id, (decimal)activity.CreditSessions!, second.Id), (entry.StudentId, entry.Sessions, entry.SourceId)));
        Assert.All(entries, entry => Assert.Equal(CreditSourceKind.ActivityResult, entry.SourceKind));

        Assert.Equal(0.5m, (await Progress(single.UserId)).TotalRecognizedSessions);
        Assert.Equal(activity.CreditSessions, (int)(await Progress(bulk.UserId)).TotalRecognizedSessions);
    }

    [Fact]
    public async Task TheDatabaseRejectsASecondEntryForTheSameSource()
    {
        var student = await database.CreateStudent();
        var source = Guid.NewGuid();
        SessionCreditEntry Entry() => new()
        {
            StudentId = student.Id, Sessions = 1, SourceKind = CreditSourceKind.ActivityResult, SourceId = source,
            RecordedBy = database.AdminId, RecordedAt = database.Clock.Now
        };
        await database.Use<LaborDbContext, int>(db => { db.SessionCredits.Add(Entry()); return db.SaveChangesAsync(); });

        await Assert.ThrowsAsync<DbUpdateException>(() =>
            database.Use<LaborDbContext, int>(db => { db.SessionCredits.Add(Entry()); return db.SaveChangesAsync(); }));
        Assert.Equal(1m, (await Progress(student.UserId)).TotalRecognizedSessions);
    }

    private Task<RegistrationDto> Register(Guid userId, Guid activityId) =>
        database.Use<RegistrationService, RegistrationDto>(service => service.RegisterAsync(userId, activityId, default));

    private Task<LaborProgress> Progress(Guid userId) =>
        database.Use<RegistrationService, LaborProgress>(service => service.MyProgressAsync(userId, default));
}
