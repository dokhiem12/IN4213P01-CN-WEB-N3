using Microsoft.EntityFrameworkCore;
using StudentLabor.Application;
using StudentLabor.Application.Features.Activities;
using StudentLabor.Application.Features.Identity;
using StudentLabor.Infrastructure.Persistence;
using Xunit;

namespace StudentLabor.Tests;

[Trait("Category", "Postgres")]
public sealed class InputValidationTests(PostgresTestDatabase database) : IClassFixture<PostgresTestDatabase>
{
    [Theory]
    [InlineData(true, "STUDENT_CODE_EXISTS")]
    [InlineData(false, "USERNAME_EXISTS")]
    public async Task T04_DuplicateNormalizedIdentityRollsBackBothRecords(bool duplicateCode, string expectedCode)
    {
        var input = StudentInput();
        var original = await Create(input);
        var before = await Counts();
        var duplicate = duplicateCode
            ? StudentInput() with { StudentCode = " " + input.StudentCode!.ToLowerInvariant() + " " }
            : StudentInput() with { Username = " " + input.Username!.ToUpperInvariant() + " " };
        var error = await Assert.ThrowsAsync<AppException>(() => Create(duplicate));
        Assert.Equal(expectedCode, error.Code);
        Assert.Equal(409, error.Status);
        Assert.Equal(before, await Counts());
        var saved = await database.Use<IdentityService, StudentDto>(service => service.FindAsync(original.Id, default));
        Assert.Equal(original, saved);
    }

    [Fact]
    public async Task T04_ConcurrentDuplicateCodeCreatesOneAccountAndOneStudent()
    {
        var first = StudentInput();
        var second = StudentInput() with { StudentCode = first.StudentCode };
        var before = await Counts();
        async Task<string?> Attempt(StudentInput input)
        {
            try { await Create(input); return null; }
            catch (AppException error) { return error.Code; }
        }
        var outcomes = await Task.WhenAll(Attempt(first), Attempt(second));
        Assert.Single(outcomes, code => code is null);
        Assert.Single(outcomes, code => code == "STUDENT_CODE_EXISTS");
        Assert.Equal((before.Users + 1, before.Students + 1, before.Activities), await Counts());
    }

    [Theory]
    [InlineData("studentCode")]
    [InlineData("username")]
    [InlineData("fullName")]
    [InlineData("className")]
    [InlineData("faculty")]
    [InlineData("initialPassword")]
    public async Task T04_InvalidStudentFieldDoesNotCreateOrphanAccount(string field)
    {
        var valid = StudentInput();
        var invalid = field switch
        {
            "studentCode" => valid with { StudentCode = new string('X', 41) },
            "username" => valid with { Username = new string('x', 101) },
            "fullName" => valid with { FullName = "  " },
            "className" => valid with { ClassName = new string('X', 101) },
            "faculty" => valid with { Faculty = new string('X', 121) },
            _ => valid with { InitialPassword = "too-short" }
        };
        var before = await Counts();
        var error = await Assert.ThrowsAsync<AppException>(() => Create(invalid));
        AssertValidation(error, field);
        Assert.Equal(before, await Counts());
    }

    [Fact]
    public async Task T04_InvalidUpdatePreservesProfileAndStudentCode()
    {
        var original = await Create(StudentInput());
        var error = await Assert.ThrowsAsync<AppException>(() => database.Use<IdentityService, StudentDto>(service =>
            service.UpdateAsync(original.Id, new("", "CHANGED DEMO", "CHANGED DEMO"), default)));
        AssertValidation(error, "fullName");
        Assert.Equal(original, await database.Use<IdentityService, StudentDto>(service => service.FindAsync(original.Id, default)));
    }

    [Theory]
    [InlineData("title")]
    [InlineData("description")]
    [InlineData("location")]
    [InlineData("startAt")]
    [InlineData("endAt")]
    [InlineData("capacity")]
    [InlineData("creditSessionsZero")]
    [InlineData("creditSessionsNegative")]
    [InlineData("creditSessionsMissing")]
    public async Task T05_InvalidActivityReturnsFieldErrorAndDoesNotWrite(string scenario)
    {
        var now = database.Clock.GetUtcNow();
        var valid = new ActivityInput("TEST DEMO", "Test validation DEMO", "DEMO", now.AddDays(1), now.AddDays(1).AddHours(2), 2, 1);
        var invalid = scenario switch
        {
            "title" => valid with { Title = new string('X', 201) },
            "description" => valid with { Description = " " },
            "location" => valid with { Location = null },
            "startAt" => valid with { StartAt = now },
            "endAt" => valid with { EndAt = valid.StartAt },
            "capacity" => valid with { Capacity = 0 },
            "creditSessionsZero" => valid with { CreditSessions = 0 },
            "creditSessionsNegative" => valid with { CreditSessions = -2 },
            _ => valid with { CreditSessions = null }
        };
        var before = await Counts();
        var error = await Assert.ThrowsAsync<AppException>(() => database.Use<ActivityService, ActivityDto>(service =>
            service.CreateAsync(database.AdminId, invalid, default)));
        AssertValidation(error, scenario.StartsWith("creditSessions", StringComparison.Ordinal) ? "creditSessions" : scenario);
        Assert.Equal(before, await Counts());
    }

    private static void AssertValidation(AppException error, string field)
    {
        Assert.Equal("VALIDATION_ERROR", error.Code);
        Assert.Equal(400, error.Status);
        Assert.NotEmpty(Assert.IsAssignableFrom<IReadOnlyDictionary<string, string[]>>(error.FieldErrors)[field]);
    }

    private static StudentInput StudentInput()
    {
        var suffix = Guid.NewGuid().ToString("N");
        return new("TEST" + suffix.ToUpperInvariant(), "Sinh viên TEST DEMO", "TEST DEMO", "TEST DEMO",
            "test." + suffix, "Generated-test-password");
    }

    private Task<StudentDto> Create(StudentInput input) =>
        database.Use<IdentityService, StudentDto>(service => service.CreateAsync(input, default));

    private Task<(int Users, int Students, int Activities)> Counts() =>
        database.Use<LaborDbContext, (int, int, int)>(async db =>
            (await db.Users.CountAsync(), await db.Students.CountAsync(), await db.Activities.CountAsync()));
}
