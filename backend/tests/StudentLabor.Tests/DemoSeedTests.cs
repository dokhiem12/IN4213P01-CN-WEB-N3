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
