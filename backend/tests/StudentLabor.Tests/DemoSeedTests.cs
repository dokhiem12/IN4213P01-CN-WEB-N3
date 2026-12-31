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

    [Fact]
    public async Task SeedOnExistingDbAcceptsSixCharPasswordForAdmin2AndCatalogAndRejectsShorter()
    {
        var originalPassword = database.Configuration["Demo:Password"];
        try
        {
            await database.Use<LaborDbContext, int>(async db =>
            {
                await db.Users.Where(x => x.Username == "admin2").ExecuteDeleteAsync();
                var facId = await db.Faculties.Where(x => x.Name == "CNTT (DEMO)").Select(x => (Guid?)x.Id).SingleOrDefaultAsync();
                if (facId is not null)
                {
                    await db.AcademicClasses.Where(x => x.FacultyId == facId.Value).ExecuteDeleteAsync();
                    await db.Faculties.Where(x => x.Id == facId.Value).ExecuteDeleteAsync();
                }
                return 0;
            });

            // Reject < 6 characters without creating admin2 or catalog.
            database.Configuration["Demo:Password"] = "12345";
            await Assert.ThrowsAsync<InvalidOperationException>(() =>
                DependencyInjection.InitializeAsync(database.Services, false, true, default));
            Assert.False(await database.Use<LaborDbContext, bool>(db => db.Users.AnyAsync(x => x.Username == "admin2")));
            Assert.False(await database.Use<LaborDbContext, bool>(db => db.Faculties.AnyAsync(x => x.Name == "CNTT (DEMO)")));

            // Accept 6 characters and create both admin2 and demo academic catalog.
            database.Configuration["Demo:Password"] = "demo66";
            await DependencyInjection.InitializeAsync(database.Services, false, true, default);
            Assert.True(await database.Use<LaborDbContext, bool>(db => db.Users.AnyAsync(x => x.Username == "admin2")));
            Assert.True(await database.Use<LaborDbContext, bool>(db =>
                (from c in db.AcademicClasses
                 join f in db.Faculties on c.FacultyId equals f.Id
                 where f.Name == "CNTT (DEMO)" && c.Name == "DEMO01"
                 select c.Id).AnyAsync()));
        }
        finally
        {
            database.Configuration["Demo:Password"] = originalPassword;
        }
    }
}
