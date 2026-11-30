using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using StudentLabor.Application;
using StudentLabor.Application.Features.Activities;
using StudentLabor.Application.Features.AI;
using StudentLabor.Application.Features.Identity;
using StudentLabor.Application.Features.Registrations;
using StudentLabor.Domain;
using StudentLabor.Infrastructure;
using Xunit;

namespace StudentLabor.Tests;

public sealed class PostgresWorkflowTests
{
    [Fact]
    [Trait("Category", "Postgres")]
    public async Task RealDatabase_WorkflowAndConcurrency()
    {
        var configured = Environment.GetEnvironmentVariable("ConnectionStrings__DefaultConnection")
            ?? throw new InvalidOperationException("Set ConnectionStrings__DefaultConnection for PostgreSQL integration tests.");
        var connection = new NpgsqlConnectionStringBuilder(configured);
        var database = "student_labor_test_" + Guid.NewGuid().ToString("N");
        await using (var admin = new NpgsqlConnection(connection.ConnectionString))
        {
            await admin.OpenAsync();
            await using var command = new NpgsqlCommand($"CREATE DATABASE {database}", admin);
            await command.ExecuteNonQueryAsync();
        }
        connection.Database = database;
        var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["ConnectionStrings:DefaultConnection"] = connection.ConnectionString,
            ["Jwt:SigningKey"] = Guid.NewGuid().ToString("N") + Guid.NewGuid().ToString("N"),
            ["Jwt:Issuer"] = "tests",
            ["Jwt:Audience"] = "tests",
            ["Demo:Password"] = "Generated-demo-test-" + Guid.NewGuid().ToString("N")
        }).Build();
        var time = new TestClock();
        var services = new ServiceCollection().AddLogging();
        services.AddSingleton<IConfiguration>(config);
        services.AddInfrastructure(config);
        services.AddSingleton<TimeProvider>(time);
        await using var provider = services.BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true, ValidateOnBuild = true });
        await DependencyInjection.InitializeAsync(provider, true, true, default);
        await DependencyInjection.InitializeAsync(provider, false, true, default);

        async Task<T> Use<TService, T>(Func<TService, Task<T>> operation) where TService : notnull
        {
            using var scope = provider.CreateScope();
            return await operation(scope.ServiceProvider.GetRequiredService<TService>());
        }
        Task<LoginDto> Login(string username) => Use<IdentityService, LoginDto>(s =>
            s.LoginAsync(new(username, config["Demo:Password"]), default));
        var adminLogin = await Login("demo.admin");
        var a = await Login("demo.student.a");
        var b = await Login("demo.student.b");
        Assert.Equal(UserRole.Admin, adminLogin.Account.Role);
        var initial = await Use<RegistrationService, StudentDashboard>(s => s.StudentDashboardAsync(a.Account.Id, default));
        Assert.Equal(3, initial.TotalRecognizedSessions);
        Assert.Equal(2, initial.RegistrationCount);
        Assert.Equal(1, initial.CompletedCount);
        var badLogin = await Assert.ThrowsAsync<AppException>(() =>
            Use<IdentityService, LoginDto>(s => s.LoginAsync(new("demo.student.a", "wrong-password"), default)));
        Assert.Equal(401, badLogin.Status);
        var duplicate = await Assert.ThrowsAsync<AppException>(() => Use<IdentityService, StudentDto>(s => s.CreateAsync(
            new("DEMO001", "DEMO", "DEMO", "DEMO", "new.demo", "Generated-password-test"), default)));
        Assert.Equal("STUDENT_CODE_EXISTS", duplicate.Code);
        await Assert.ThrowsAsync<AppException>(() => Login("new.demo"));

        var list = await Use<ActivityService, Page<ActivityDto>>(s => s.ListAsync(new(), true, false, default));
        Assert.DoesNotContain(list.Items, x => x.Status == ActivityStatus.Draft);
        var full = list.Items.Single(x => x.Title == "Hỗ trợ sự kiện");
        var fullError = await Assert.ThrowsAsync<AppException>(() => Use<RegistrationService, RegistrationDto>(s =>
            s.RegisterAsync(a.Account.Id, full.Id, default)));
        Assert.Equal("ACTIVITY_FULL", fullError.Code);
        var last = list.Items.Single(x => x.Title == "Hỗ trợ thư viện");
        async Task<bool> Attempt(Guid user, Guid activity)
        {
            try { await Use<RegistrationService, RegistrationDto>(s => s.RegisterAsync(user, activity, default)); return true; }
            catch (AppException error) when (error.Status == 409) { return false; }
        }
        var race = await Task.WhenAll(Attempt(a.Account.Id, last.Id), Attempt(b.Account.Id, last.Id));
        Assert.Single(race, x => x);
        var count = await Use<ActivityService, ActivityDto>(s => s.GetAsync(last.Id, true, default));
        Assert.Equal(1, count.RegisteredCount);
        var first = list.Items.Single(x => x.Title == "Vệ sinh khuôn viên trường");
        var overlap = list.Items.Single(x => x.Title == "Vệ sinh phòng học");
        var studentRace = await Task.WhenAll(Attempt(a.Account.Id, first.Id), Attempt(a.Account.Id, overlap.Id));
        Assert.Single(studentRace, x => x);
        Assert.Equal(3, (await Use<RegistrationService, LaborTotals>(s => s.MyTotalsAsync(a.Account.Id, default))).TotalRecognizedSessions);
        var past = list.Items.Single(x => x.Title == "Sắp xếp tài liệu");
        var rows = await Use<RegistrationService, Page<ActivityRegistration>>(s => s.ForActivityAsync(past.Id, 1, default));
        var registration = Assert.Single(rows.Items);
        await Use<ParticipationService, AttendanceDto>(s => s.MarkAsync(adminLogin.Account.Id, past.Id, registration.Id, AttendanceStatus.Present, default));
        Assert.Equal(3, (await Use<RegistrationService, LaborTotals>(s => s.MyTotalsAsync(a.Account.Id, default))).TotalRecognizedSessions);
        await Task.WhenAll(
            Use<ParticipationService, ResultDto>(s => s.ConfirmAsync(adminLogin.Account.Id, past.Id, registration.Id, default)),
            Use<ParticipationService, ResultDto>(s => s.ConfirmAsync(adminLogin.Account.Id, past.Id, registration.Id, default)));
        Assert.Equal(5, (await Use<RegistrationService, LaborTotals>(s => s.MyTotalsAsync(a.Account.Id, default))).TotalRecognizedSessions);
        await Assert.ThrowsAsync<AppException>(() => Use<ParticipationService, AttendanceDto>(s =>
            s.MarkAsync(adminLogin.Account.Id, past.Id, registration.Id, AttendanceStatus.Absent, default)));
        await Use<ActivityService, ActivityDto>(s => s.TransitionAsync(past.Id, ActivityStatus.Completed, default));
        var conversation = await Use<ChatService, ConversationDto>(s => s.CreateAsync(a.Account.Id, default));
        await Assert.ThrowsAsync<AppException>(() => Use<ChatService, Page<ChatDto>>(s => s.HistoryAsync(b.Account.Id, conversation.Id, 1, default)));
        var missingAi = await Assert.ThrowsAsync<AppException>(() => Use<ChatService, ChatDto>(s => s.SendAsync(a.Account.Id, conversation.Id, new("Xin chào"), default)));
        Assert.Equal("AI_NOT_CONFIGURED", missingAi.Code);
        var available = list.Items.Single(x => x.Title == "Chăm sóc cây xanh");
        PendingAction action;
        // Prepare is normally saved by the chat use case in the same scope.
        using (var scope = provider.CreateScope())
        {
            var actions = scope.ServiceProvider.GetRequiredService<AiActions>();
            action = await actions.PrepareAsync(a.Account.Id, conversation.Id, available.Id, default);
            await scope.ServiceProvider.GetRequiredService<IAiRepository>().SaveAsync(default);
        }
        await Assert.ThrowsAsync<AppException>(() => Use<AiActions, RegistrationDto>(s => s.ConfirmAsync(b.Account.Id, action.Id, default)));
        var confirmations = await Task.WhenAll(
            Use<AiActions, RegistrationDto>(s => s.ConfirmAsync(a.Account.Id, action.Id, default)),
            Use<AiActions, RegistrationDto>(s => s.ConfirmAsync(a.Account.Id, action.Id, default)));
        Assert.Equal(confirmations[0].Id, confirmations[1].Id);
        Console.WriteLine($"PostgreSQL evidence database: {database}");
    }
    private sealed class TestClock : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => DateTimeOffset.UtcNow;
    }
}
