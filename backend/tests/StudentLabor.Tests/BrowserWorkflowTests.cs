using System.Diagnostics;
using System.Text;
using System.Text.Json;
using StudentLabor.Infrastructure.AI;
using StudentLabor.Infrastructure.Persistence;
using StudentLabor.Application.Features.Activities;
using StudentLabor.Domain;
using Xunit;

namespace StudentLabor.Tests;

[Trait("Category", "Postgres"), Trait("Suite", "Browser")]
[Collection("Browser workflows")]
public sealed class BrowserWorkflowTests
{
    [BrowserFact]
    public async Task RealApiAndPostgresSupportBrowserWorkflow()
    {
        var database = new PostgresTestDatabase();
        await database.InitializeAsync();
        try
        {
            // Synthetic usage metadata for UI aggregation tests only; never evidence of real provider calls.
            await database.Use<LaborDbContext, int>(async db =>
            {
                db.AddRange(
                    new AiUsage { RequestId = Guid.NewGuid(), Operation = "chat", Model = "TEST REPORT DEMO", Status = "ok", InputTokens = 120, OutputTokens = 25, CreatedAt = database.Clock.GetUtcNow() },
                    new AiUsage { RequestId = Guid.NewGuid(), Operation = "chat", Model = "TEST REPORT DEMO", Status = "http_429", CreatedAt = database.Clock.GetUtcNow() },
                    new AiUsage { RequestId = Guid.NewGuid(), Operation = "moderation", Model = "TEST MODERATION DEMO", Status = "ok", CreatedAt = database.Clock.GetUtcNow() });
                return await db.SaveChangesAsync();
            });
            var startAt = new DateTimeOffset(2030, 1, 10, 1, 0, 0, TimeSpan.Zero);
            var activity = await database.Use<ActivityService, ActivityDto>(service => service.CreateAsync(database.AdminId,
                new("TEST AI DEMO " + Guid.NewGuid().ToString("N"), "Scripted AI provider, TEST only", "DEMO",
                    startAt, startAt.AddHours(2), 2, 2), default));
            await database.Use<ActivityService, ActivityDto>(service => service.TransitionAsync(activity.Id, ActivityStatus.Open, default));
            database.Ai.Replies.Enqueue(new("", [new("browser-test-only", "RegisterActivity", JsonSerializer.Serialize(new { activityId = activity.Id }))]));
            // The browser replays several users' work within seconds; the per-user limit has its own test.
            database.Configuration["RateLimiting:AuthenticatedPermitLimit"] = "5000";
            await using var factory = new ApiTestFactory(database);
            factory.UseKestrel(0);
            using var client = factory.CreateClient();
            Assert.True(client.BaseAddress!.IsLoopback);
            Assert.NotEqual(80, client.BaseAddress.Port);
            await BrowserTestRunner.RunAsync(database, client.BaseAddress, activity.Id, false);
        }
        finally { await database.DisposeAsync(); }
    }
}

[CollectionDefinition("Browser workflows", DisableParallelization = true)]
public sealed class BrowserWorkflowCollection { }

internal static class BrowserTestRunner
{
    public static string RepositoryRoot => Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "../../../../../../"));
    public static async Task RunAsync(PostgresTestDatabase database, Uri address, Guid activityId, bool live)
    {
            var repo = RepositoryRoot;
            var start = new ProcessStartInfo
            {
                FileName = OperatingSystem.IsWindows() ? "cmd.exe" : "npm",
                WorkingDirectory = Path.Combine(repo, "frontend"),
                UseShellExecute = false,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                StandardOutputEncoding = Encoding.UTF8,
                StandardErrorEncoding = Encoding.UTF8,
                CreateNoWindow = true
            };
            if (OperatingSystem.IsWindows())
            {
                start.ArgumentList.Add("/d");
                start.ArgumentList.Add("/c");
                start.ArgumentList.Add(live ? "npm.cmd run test:e2e:live" : "npm.cmd run test:e2e:workflow");
            }
            else
            {
                start.ArgumentList.Add("run");
                start.ArgumentList.Add(live ? "test:e2e:live" : "test:e2e:workflow");
            }
            // Frontend/browser processes receive only generated test credentials.
            foreach (var key in start.Environment.Keys.Where(key =>
                         key.StartsWith("OpenAI__", StringComparison.OrdinalIgnoreCase) ||
                         key.StartsWith("Jwt__", StringComparison.OrdinalIgnoreCase) ||
                         key.StartsWith("ConnectionStrings__", StringComparison.OrdinalIgnoreCase) ||
                         key.StartsWith("Demo__", StringComparison.OrdinalIgnoreCase) ||
                         key is "POSTGRES_PASSWORD" or "OPENAI_API_KEY" ||
                         key.Equals("GEMINI_API_KEY", StringComparison.OrdinalIgnoreCase) ||
                         key.Equals("CLOUDFLARE_API_TOKEN", StringComparison.OrdinalIgnoreCase)).ToArray())
                start.Environment.Remove(key);
            start.Environment["WORKFLOW_API_URL"] = address.GetLeftPart(UriPartial.Authority);
            start.Environment["WORKFLOW_DEMO_PASSWORD"] = database.Configuration["Demo:Password"];
            start.Environment["WORKFLOW_AI_ACTIVITY_ID"] = activityId.ToString();
            var runId = Guid.NewGuid().ToString("N");
            start.Environment["WORKFLOW_RUN_ID"] = runId;
            Console.WriteLine("Browser run id: " + runId);
            using var process = Process.Start(start) ?? throw new InvalidOperationException("Could not start Playwright.");
            var stdout = process.StandardOutput.ReadToEndAsync();
            var stderr = process.StandardError.ReadToEndAsync();
            try
            {
                using var timeout = new CancellationTokenSource(TimeSpan.FromMinutes(live ? 15 : 10));
                try { await process.WaitForExitAsync(timeout.Token); }
                catch (OperationCanceledException)
                {
                    process.Kill(entireProcessTree: true);
                    Assert.Fail("Playwright did not finish in time." + Environment.NewLine + await stdout);
                }
                var output = await stdout;
                var errors = await stderr;
                Assert.True(process.ExitCode == 0, output + Environment.NewLine + errors);
                Console.WriteLine(output);
            }
            finally
            {
                if (!process.HasExited) process.Kill(entireProcessTree: true);
            }
    }
}

public sealed class BrowserFactAttribute : FactAttribute
{
    public BrowserFactAttribute()
    {
        if (Environment.GetEnvironmentVariable("RUN_BROWSER_E2E") != "1")
            Skip = "Opt in with RUN_BROWSER_E2E=1. Requires Chrome and frontend dependencies.";
    }
}
