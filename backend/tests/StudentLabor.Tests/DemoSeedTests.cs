using Microsoft.EntityFrameworkCore;
using StudentLabor.Infrastructure;
using StudentLabor.Infrastructure.Persistence;
using Xunit;

namespace StudentLabor.Tests;

[Trait("Category", "Postgres")]
public sealed class DemoSeedTests : IClassFixture<PostgresTestDatabase>
{
    private readonly PostgresTestDatabase database;
    public DemoSeedTests(PostgresTestDatabase database) => this.database = database;

    [Fact]
    public async Task UpgradeKeepsAccountIdsAndPasswordsAndRejectsNameCollisions()
    {
        Task<string[]> Snapshot() => database.Use<LaborDbContext, string[]>(async db =>
            (await db.Users.AsNoTracking().OrderBy(x => x.Id).ToListAsync())
                .Select(x => $"{x.Id}:{x.Username}:{x.Role}:{x.PasswordHash}").ToArray());
        var before = await Snapshot();
        async Task Rename(string from, string to) =>
            Assert.Equal(1, await database.Use<LaborDbContext, int>(db => db.Users.Where(x => x.Username == from)
                .ExecuteUpdateAsync(update => update.SetProperty(x => x.Username, to))));
        await Rename("admin", "demo.admin");
        await Rename("sinhvien1", "demo.student.a");
        await Rename("demo.student.b", "sinhvien1");
        var conflicted = await Snapshot();
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            DependencyInjection.InitializeAsync(database.Services, false, true, default));
        Assert.Equal(conflicted, await Snapshot());

        await Rename("sinhvien1", "demo.student.b");
        await DependencyInjection.InitializeAsync(database.Services, false, true, default);
        await DependencyInjection.InitializeAsync(database.Services, false, true, default);
        Assert.Equal(before, await Snapshot());
    }

    [Fact]
    public async Task ExistingDemoSeedIsNoOpAfterLocalPasswordConfigurationChanges()
    {
        var before = await database.Use<LaborDbContext, string[]>(db => db.Users.AsNoTracking().OrderBy(x => x.Id)
            .Select(x => x.PasswordHash).ToArrayAsync());
        var activities = await database.Use<LaborDbContext, int>(db => db.Activities.CountAsync());
        database.Configuration["Demo:Password"] = "123456";
        await DependencyInjection.InitializeAsync(database.Services, false, true, default);
        var after = await database.Use<LaborDbContext, string[]>(db => db.Users.AsNoTracking().OrderBy(x => x.Id)
            .Select(x => x.PasswordHash).ToArrayAsync());
        Assert.Equal(before, after);
        Assert.Equal(activities, await database.Use<LaborDbContext, int>(db => db.Activities.CountAsync()));
    }
}
