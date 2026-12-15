using Microsoft.EntityFrameworkCore;
using StudentLabor.Application.Features.AI;
using StudentLabor.Infrastructure.Persistence;
using StudentLabor.Tests.Unit;
using Xunit;

namespace StudentLabor.Tests;

// Real pgvector/transactions with deterministic synthetic vectors, not real AI evidence.
[Trait("Category", "Postgres")]
public sealed class KnowledgePostgresTests(PostgresTestDatabase database) : IClassFixture<PostgresTestDatabase>
{
    [Fact]
    public async Task T26_ConcurrentIngestPublishesOneActiveDocument()
    {
        var input = Input();
        await Task.WhenAll(Ingest(input), Ingest(input));
        Assert.Equal(1, await database.Use<LaborDbContext, int>(db => db.Set<KnowledgeDocument>().CountAsync(x => x.SourceLabel == input.SourceLabel)));
        Assert.Equal(0, await Ingest(input));
        var hits = await Search("unit-v1", [1, 0, 0]);
        Assert.Contains(hits, hit => hit.Citation.Title == input.Title && hit.CosineDistance < .0001);
    }

    [Fact]
    public async Task T26_NewVersionDeactivatesOldSourceAndChangesRetrievedContent()
    {
        var input = Input();
        await Ingest(input);
        await Ingest(input with { Version = "2", Markdown = "# DEMO\nNội dung phiên bản hai DEMO" });
        var docs = await database.Use<LaborDbContext, KnowledgeDocument[]>(db => db.Set<KnowledgeDocument>().Where(x => x.SourceLabel == input.SourceLabel).ToArrayAsync());
        Assert.Equal(2, docs.Length);
        Assert.Equal("2", Assert.Single(docs, document => document.Active).Version);
        Assert.DoesNotContain(await Search("unit-v1", [1, 0, 0]), hit => hit.Citation.Title == input.Title && hit.Citation.Version == "1");
    }

    [Fact]
    public async Task T26_ModelAndDimensionReindexDoesNotMixVectorSpaces()
    {
        var input = Input();
        await Ingest(input);
        await Ingest(input with { Version = "2" }, "unit-v2", [1, 0, 0, 0]);
        Assert.DoesNotContain(await Search("unit-v1", [1, 0, 0]), hit => hit.Citation.Title == input.Title);
        Assert.Contains(await Search("unit-v2", [1, 0, 0, 0]), hit => hit.Citation.Title == input.Title && hit.Citation.Version == "2");
        Assert.Empty(await Search("unit-v2", [1, 0, 0]));
    }

    [Fact]
    public async Task T26_FailedPublishRollsBackDeactivationOfPreviousVersion()
    {
        var input = Input();
        await Ingest(input);
        await Assert.ThrowsAnyAsync<Exception>(() => database.Use<IKnowledgeRepository, int>(async repository =>
        {
            await repository.PublishAsync(new(input with { Version = "2" }, "different-hash", "unit-v1", 3),
                [new("DEMO", "Invalid TEST vector", [float.NaN, 0, 0])], default);
            return 0;
        }));
        var docs = await database.Use<LaborDbContext, KnowledgeDocument[]>(db => db.Set<KnowledgeDocument>().Where(x => x.SourceLabel == input.SourceLabel).ToArrayAsync());
        Assert.Equal("1", Assert.Single(docs).Version);
        Assert.True(docs[0].Active);
        Assert.Contains(await Search("unit-v1", [1, 0, 0]), hit => hit.Citation.Title == input.Title);
    }

    private Task<int> Ingest(KnowledgeInput input, string model = "unit-v1", float[]? vector = null) =>
        database.Use<IKnowledgeRepository, int>(repository => new KnowledgeService(new UnitAiProvider { Embedding = _ => vector ?? [1, 0, 0] },
            repository, new(true, model, vector?.Length ?? 3, 5, .45, 5, 1, 4, 4000)).IngestAsync(input, default));
    private Task<IReadOnlyList<KnowledgeHit>> Search(string model, float[] vector) =>
        database.Use<IKnowledgeRepository, IReadOnlyList<KnowledgeHit>>(repository => repository.SearchAsync(model, vector, 10, default));
    private static KnowledgeInput Input()
    {
        var label = "unit-" + Guid.NewGuid().ToString("N");
        return new(label, label + " DEMO", "1", true, "# DEMO\nNội dung ban đầu DEMO");
    }
}
