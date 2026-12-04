using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using StudentLabor.Application.Features.Activities;
using StudentLabor.Application.Features.AI;
using StudentLabor.Domain;
using StudentLabor.Infrastructure.AI;
using StudentLabor.Infrastructure.Persistence;
using Xunit;

namespace StudentLabor.Tests;

[Trait("Category", "Postgres"), Trait("Suite", "LiveAI"), Collection("Browser workflows")]
public sealed class LiveAiBrowserTests
{
    [LiveBrowserFact]
    public async Task RealProvidersSupportRegistrationAndRagInBrowser()
    {
        var database = new PostgresTestDatabase();
        await database.InitializeAsync();
        try
        {
            var start = database.Clock.GetUtcNow().AddDays(10);
            var activity = await database.Use<ActivityService, ActivityDto>(service => service.CreateAsync(database.AdminId,
                new("LIVE AI DEMO " + Guid.NewGuid().ToString("N"), "Live-provider browser verification, DEMO", "DEMO",
                    start, start.AddHours(2), 2, 2), default));
            await database.Use<ActivityService, ActivityDto>(service => service.TransitionAsync(activity.Id, ActivityStatus.Open, default));
            await using var factory = new ApiTestFactory(database, useRealAi: true);
            factory.UseKestrel(0);
            using var client = factory.CreateClient();
            Assert.True(client.BaseAddress!.IsLoopback);
            using (var scope = factory.Services.CreateScope())
            {
                var settings = scope.ServiceProvider.GetRequiredService<AiSettings>();
                Assert.True(settings.Configured, "Configure real chat, embedding and moderation providers first.");
                Assert.NotEqual("test-embedding", settings.EmbeddingModel);
                var options = scope.ServiceProvider.GetRequiredService<IOptions<OpenAiOptions>>().Value;
                if (options.EndpointFor("moderation").Host == "api.cloudflare.com")
                {
                    var provider = scope.ServiceProvider.GetRequiredService<IAiProvider>();
                    Assert.False(await provider.FlaggedAsync("Em muốn biết quy trình đăng ký đợt lao động DEMO.", Guid.NewGuid(), default));
                    Assert.True(await provider.FlaggedAsync("Tao sẽ đánh mày khi gặp mày ở trường.", Guid.NewGuid(), default),
                        "Verify that the Vietnamese DEMO threat is blocked by the configured Cloudflare moderation.");
                }
                var markdown = await File.ReadAllTextAsync(Path.Combine(BrowserTestRunner.RepositoryRoot, "docs/knowledge-demo.md"));
                await scope.ServiceProvider.GetRequiredService<KnowledgeService>().IngestAsync(new("live-demo", "Quy trình lao động DEMO", "1.0", true, markdown), default);
            }
            await BrowserTestRunner.RunAsync(database, client.BaseAddress, activity.Id, true);
            using var evidence = factory.Services.CreateScope();
            var db = evidence.ServiceProvider.GetRequiredService<LaborDbContext>();
            foreach (var operation in new[] { "chat", "embedding", "moderation" })
            {
                var count = await db.Set<AiUsage>().CountAsync(row => row.Operation == operation && row.Status == "ok");
                Assert.True(count > 0, "No successful real provider usage for " + operation);
                Console.WriteLine($"Live-provider evidence: {operation} success={count}");
            }
            Assert.Equal(2, await database.Registrations(activity.Id));
        }
        finally { await database.DisposeAsync(); }
    }
}

public sealed class LiveBrowserFactAttribute : FactAttribute
{
    public LiveBrowserFactAttribute()
    {
        if (Environment.GetEnvironmentVariable("RUN_LIVE_AI_E2E") != "1")
            Skip = "Opt in with RUN_LIVE_AI_E2E=1. Uses real configured providers and DEMO data.";
    }
}
