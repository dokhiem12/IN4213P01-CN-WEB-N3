using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using StudentLabor.Application;
using StudentLabor.Application.Features.Activities;
using StudentLabor.Application.Features.AI;
using StudentLabor.Application.Features.Identity;
using StudentLabor.Domain;
using StudentLabor.Infrastructure;
using StudentLabor.Infrastructure.Persistence;
using Xunit;

namespace StudentLabor.Tests;

public sealed class PostgresTestDatabase : IAsyncLifetime
{
    public ServiceProvider Services { get; private set; } = null!;
    public ControlledClock Clock { get; } = new();
    public ScriptedAiProvider Ai { get; } = new();
    public Guid AdminId { get; private set; }
    public IConfiguration Configuration { get; private set; } = null!;
    public bool SeedDemoData { get; init; } = true;

    public async Task InitializeAsync()
    {
        var connection = new NpgsqlConnectionStringBuilder(
            Environment.GetEnvironmentVariable("ConnectionStrings__DefaultConnection")
            ?? throw new InvalidOperationException("Set ConnectionStrings__DefaultConnection for PostgreSQL tests."));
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
            ["Jwt:Issuer"] = "tests", ["Jwt:Audience"] = "tests",
            ["Demo:Password"] = "Generated-test-password-" + Guid.NewGuid().ToString("N"),
            ["Demo:RequiredSessions"] = "18",
            ["OpenAI:ApiKey"] = "test-only-fake-provider",
            ["OpenAI:ChatModel"] = "test-chat",
            ["OpenAI:EmbeddingModel"] = "test-embedding",
            ["OpenAI:EmbeddingDimensions"] = "3",
            ["OpenAI:ModerationModel"] = "test-moderation"
        }).Build();
        Configuration = config;
        var services = new ServiceCollection().AddLogging();
        services.AddSingleton<IConfiguration>(config);
        services.AddInfrastructure(config);
        services.AddSingleton<TimeProvider>(Clock);
        services.AddSingleton<IAiProvider>(Ai);
        Services = services.BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true, ValidateOnBuild = true });
        await DependencyInjection.InitializeAsync(Services, true, SeedDemoData, default);
        if (!SeedDemoData)
        {
            using var scope = Services.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<LaborDbContext>();
            var admin = new UserAccount { Username = "admin", PasswordHash = "", Role = UserRole.Admin, CreatedAt = Clock.GetUtcNow() };
            admin.PasswordHash = scope.ServiceProvider.GetRequiredService<IPasswordAdapter>().Hash(admin, config["Demo:Password"]!);
            db.Add(admin);
            await db.SaveChangesAsync();
        }
        AdminId = await Use<LaborDbContext, Guid>(db => db.Users.Where(x => x.Role == UserRole.Admin && x.Username == "admin").Select(x => x.Id).SingleAsync());
        await Use<LaborDbContext, int>(async db =>
        {
            var now = Clock.GetUtcNow();
            async Task EnsurePair(string facName, params string[] classes)
            {
                var fac = await db.Faculties.SingleOrDefaultAsync(x => x.Name.ToLower() == facName.ToLower());
                if (fac is null)
                {
                    fac = new AcademicFaculty { Name = facName, IsActive = true, CreatedAt = now };
                    db.Faculties.Add(fac);
                    await db.SaveChangesAsync();
                }
                foreach (var cls in classes)
                {
                    if (!await db.AcademicClasses.AnyAsync(x => x.FacultyId == fac.Id && x.Name.ToLower() == cls.ToLower()))
                        db.AcademicClasses.Add(new AcademicClass { FacultyId = fac.Id, Name = cls, IsActive = true, CreatedAt = now });
                }
            }
            await EnsurePair("DEMO", "TEST", "DEMO01");
            await EnsurePair("TEST DEMO", "TEST DEMO");
            await EnsurePair("Khoa DEMO", "TEST", "TEST2");
            return await db.SaveChangesAsync();
        });
        Console.WriteLine("PostgreSQL test evidence: " + database);
    }

    public Task DisposeAsync() => Services.DisposeAsync().AsTask();

    public async Task<T> Use<TService, T>(Func<TService, Task<T>> operation) where TService : notnull
    {
        using var scope = Services.CreateScope();
        return await operation(scope.ServiceProvider.GetRequiredService<TService>());
    }

    public async Task<TestStudent> CreateStudent()
    {
        var suffix = Guid.NewGuid().ToString("N");
        var student = await Use<IdentityService, StudentDto>(service => service.CreateAsync(
            new("TEST" + suffix, "Sinh viên TEST DEMO", "TEST", "DEMO", "test." + suffix, "Generated-test-password"), default));
        var userId = await Use<LaborDbContext, Guid>(db => db.Students.Where(x => x.Id == student.Id).Select(x => x.UserId).SingleAsync());
        return new(student.Id, userId);
    }

    public async Task<ActivityDto> CreateActivity(int capacity = 2)
    {
        var start = Clock.GetUtcNow().AddDays(2);
        // The shared test clock moves between tests; keep generated activities out of the reserved Saturday afternoon.
        while (LaborCalendar.OverlapsReservedTime(start, start.AddHours(2))) start = start.AddDays(1);
        var activity = await Use<ActivityService, ActivityDto>(service => service.CreateAsync(AdminId,
            new("TEST DEMO " + Guid.NewGuid().ToString("N"), "Công việc kiểm thử DEMO", "Địa điểm DEMO",
                start, start.AddHours(2), 2, capacity), default));
        return await Use<ActivityService, ActivityDto>(service => service.TransitionAsync(activity.Id, ActivityStatus.Open, default));
    }

    public async Task<PendingAction> Prepare(Guid userId, Guid activityId)
    {
        using var scope = Services.CreateScope();
        var conversation = await scope.ServiceProvider.GetRequiredService<ChatService>().CreateAsync(userId, default);
        var action = await scope.ServiceProvider.GetRequiredService<AiActions>().PrepareAsync(userId, conversation.Id, activityId, default);
        await scope.ServiceProvider.GetRequiredService<IAiRepository>().SaveAsync(default);
        return action;
    }

    public Task<int> Registrations(Guid activityId) =>
        Use<LaborDbContext, int>(db => db.Registrations.CountAsync(x => x.ActivityId == activityId));

    public static ActivityInput Input(ActivityDto activity) =>
        new(activity.Title, activity.Description, activity.Location, activity.StartAt, activity.EndAt,
            activity.CreditSessions, activity.Capacity, activity.RegistrationDeadline, activity.EnrollmentMode,
            activity.EligibleFaculty, activity.EligibleClassName, activity.CompletionCriteria);
}

public sealed record TestStudent(Guid Id, Guid UserId);

public sealed class ControlledClock : TimeProvider
{
    public DateTimeOffset Now { get; set; } = new(2030, 1, 1, 0, 0, 0, TimeSpan.Zero);
    public override DateTimeOffset GetUtcNow() => Now;
}

// This provider is test-only and never contacts an external AI service.
public sealed class ScriptedAiProvider : IAiProvider
{
    public async Task<AiReply> StreamChatAsync(IReadOnlyList<AiMessage> messages, IReadOnlyList<AiTool> tools,
        Guid requestId, Func<CancellationToken, Task> onUpdate, CancellationToken ct)
    {
        var reply = await ChatAsync(messages, tools, requestId, ct);
        await onUpdate(ct);
        return reply;
    }

    public Queue<AiReply> Replies { get; } = new();
    public int ModerationCalls { get; private set; }
    public int ChatCalls { get; private set; }
    public int FailModerationAt { get; set; }
    public bool BlockInput { get; set; }
    public bool FailChat { get; set; }
    public List<AiMessage> ObservedMessages { get; } = [];

    public void Reset()
    {
        Replies.Clear();
        ObservedMessages.Clear();
        ModerationCalls = 0;
        ChatCalls = 0;
        FailModerationAt = 0;
        BlockInput = false;
        FailChat = false;
    }

    public Task<AiReply> ChatAsync(IReadOnlyList<AiMessage> messages, IReadOnlyList<AiTool> tools, Guid requestId, CancellationToken ct)
    {
        ChatCalls++;
        ObservedMessages.AddRange(messages);
        if (FailChat) throw new AppException("AI_PROVIDER_UNAVAILABLE", "Lỗi provider giả lập TEST.", 503);
        return Task.FromResult(Replies.Count > 0 ? Replies.Dequeue() : new AiReply("""{"answer":"Kết quả TEST DEMO","citationChunkIds":[]}""", []));
    }

    public Task<bool> FlaggedAsync(string text, Guid requestId, CancellationToken ct)
    {
        ModerationCalls++;
        if (ModerationCalls == FailModerationAt)
            throw new AppException("AI_PROVIDER_UNAVAILABLE", "Lỗi kiểm duyệt giả lập TEST.", 503);
        return Task.FromResult(BlockInput);
    }

    public Task<float[]> EmbedAsync(string text, Guid requestId, CancellationToken ct) =>
        Task.FromResult(new float[] { 1, 0, 0 }); // Questions without a tool call always search the (empty) TEST index.
}
