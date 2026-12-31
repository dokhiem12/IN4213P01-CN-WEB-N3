using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using StudentLabor.Application;
using StudentLabor.Application.Features.Registrations;
using StudentLabor.Domain;
using StudentLabor.Infrastructure.Persistence;
using Xunit;

namespace StudentLabor.Tests;

[Trait("Category", "Postgres")]
public sealed class QrAttendancePostgresTests(PostgresTestDatabase database) : IClassFixture<PostgresTestDatabase>
{
    [Fact]
    public async Task QrCheckInWaitsForActivityLockAndIsRejectedOnceActivityIsCompleted()
    {
        var student = await database.CreateStudent();
        var activity = await database.CreateActivity();
        var registration = await database.Use<RegistrationService, RegistrationDto>(service =>
            service.RegisterAsync(student.UserId, activity.Id, default));
        database.Clock.Now = activity.EndAt.AddMinutes(1);
        var token = await database.Use<QrAttendanceService, QrTokenDto>(service =>
            service.IssueQrTokenAsync(activity.Id, database.AdminId, AttendanceVisitKind.CheckIn, default));

        using var scope = database.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<LaborDbContext>();
        await using var completing = await db.Database.BeginTransactionAsync();
        await db.Activities.Where(x => x.Id == activity.Id)
            .ExecuteUpdateAsync(update => update.SetProperty(x => x.Status, ActivityStatus.Completed));

        var scan = Task.Run(() => database.Use<QrAttendanceService, QrCheckInResultDto>(service =>
            service.RedeemQrTokenAsync(token.Token, student.UserId, default)));
        // Do not commit until PostgreSQL reports that the scan is really waiting for the activity row.
        var deadline = DateTime.UtcNow.AddSeconds(15);
        while (!scan.IsCompleted && !await IsBlockedByCurrentTransaction(db) && DateTime.UtcNow < deadline)
            await Task.Delay(25);
        Assert.False(scan.IsCompleted, "The scan finished without waiting for the activity lock.");
        Assert.True(await IsBlockedByCurrentTransaction(db));
        await completing.CommitAsync();

        var error = await Assert.ThrowsAsync<AppException>(() => scan);
        Assert.Equal("ATTENDANCE_LOCKED", error.Code);
        Assert.False(await database.Use<LaborDbContext, bool>(context =>
            context.Attendances.AnyAsync(x => x.RegistrationId == registration.Id)));
    }

    private static Task<bool> IsBlockedByCurrentTransaction(LaborDbContext db) =>
        db.Database.SqlQuery<bool>($"""
            SELECT EXISTS (SELECT 1 FROM pg_locks
                WHERE NOT granted AND pg_backend_pid() = ANY (pg_blocking_pids(pid))) AS "Value"
            """).SingleAsync();
}
