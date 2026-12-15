using StudentLabor.Domain;
using Microsoft.EntityFrameworkCore;
using Pgvector;
using Pgvector.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using StudentLabor.Application;
using StudentLabor.Application.Features.AI;
namespace StudentLabor.Infrastructure.Persistence;

public sealed class KnowledgeDocument
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public required string SourceLabel { get; set; }
    public required string Title { get; set; }
    public required string Version { get; set; }
    public required string ContentHash { get; set; }
    public required string Model { get; set; }
    public int Dimensions { get; set; }
    public bool IsDemo { get; set; }
    public bool Active { get; set; }
}
public sealed class KnowledgeChunk
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid DocumentId { get; set; }
    public int Ordinal { get; set; }
    public required string Section { get; set; }
    public required string Content { get; set; }
    public required Vector Embedding { get; set; }
}

public sealed partial class LaborDbContext
{
    private static void ConfigureAi(ModelBuilder model)
    {
        model.Entity<StudentLabor.Infrastructure.AI.AiUsage>().ToTable("ai_usage_logs")
            .HasIndex(x => x.RequestId);
        model.Entity<Conversation>().ToTable("conversations").HasIndex(x => x.UserId);
        model.Entity<ChatTurn>().ToTable("chat_turns").HasIndex(x => new { x.ConversationId, x.CreatedAt });
        model.Entity<ChatTurn>().HasOne<Conversation>().WithMany().HasForeignKey(x => x.ConversationId);
        model.Entity<PendingAction>().ToTable("pending_actions");
        model.Entity<PendingAction>().Property(x => x.State).HasConversion<string>();
        model.Entity<PendingAction>().HasOne<Conversation>().WithMany().HasForeignKey(x => x.ConversationId);
        model.Entity<KnowledgeDocument>().ToTable("knowledge_documents").HasIndex(x => x.SourceLabel).IsUnique().HasFilter("\"Active\"");
        model.Entity<KnowledgeChunk>().ToTable("knowledge_chunks").HasIndex(x => new { x.DocumentId, x.Ordinal }).IsUnique();
        model.Entity<KnowledgeChunk>().Property(x => x.Embedding).HasColumnType("vector");
        model.Entity<KnowledgeChunk>().HasOne<KnowledgeDocument>().WithMany().HasForeignKey(x => x.DocumentId);
    }
}
public sealed class AiRepository(LaborDbContext db) : IAiRepository
{
    public Task<Conversation?> GetConversationAsync(Guid userId, Guid id, CancellationToken ct) =>
        db.Set<Conversation>().SingleOrDefaultAsync(x => x.Id == id && x.UserId == userId, ct);
    public async Task<Page<ConversationDto>> ListConversationsAsync(Guid userId, int page, CancellationToken ct) =>
        Page<ConversationDto>.From(await db.Set<Conversation>().Where(x => x.UserId == userId)
            .OrderByDescending(x => x.UpdatedAt).ThenBy(x => x.Id).Skip(Page<ConversationDto>.Offset(page)).Take(21)
            .Select(x => new ConversationDto(x.Id, x.CreatedAt, x.UpdatedAt)).ToListAsync(ct), page);
    public Task AddConversationAsync(Conversation conversation, CancellationToken ct)
    {
        db.Add(conversation);
        return Task.CompletedTask;
    }
    public async Task<Page<ChatTurn>> ListTurnsAsync(Guid conversationId, int page, CancellationToken ct) =>
        Page<ChatTurn>.From(await db.Set<ChatTurn>().AsNoTracking().Where(x => x.ConversationId == conversationId)
            .OrderByDescending(x => x.CreatedAt).ThenBy(x => x.Id).Skip(Page<ChatTurn>.Offset(page)).Take(21).ToListAsync(ct), page);
    public async Task<IReadOnlyList<ChatTurn>> GetContextAsync(Guid conversationId, Guid excludedTurn, CancellationToken ct) =>
        await db.Set<ChatTurn>().AsNoTracking().Where(x => x.ConversationId == conversationId && x.Id != excludedTurn &&
            x.Answer != null && x.ErrorCode == null).OrderByDescending(x => x.CreatedAt).ThenBy(x => x.Id).Take(8).ToListAsync(ct);
    public Task AddTurnAsync(ChatTurn turn, CancellationToken ct)
    {
        db.Add(turn);
        return Task.CompletedTask;
    }
    public async Task<PendingAction?> GetActionAsync(Guid userId, Guid id, bool lockRow, CancellationToken ct)
    {
        if (!lockRow) return await db.Set<PendingAction>().SingleOrDefaultAsync(x => x.Id == id && x.UserId == userId, ct);
        return (await db.Set<PendingAction>().FromSqlInterpolated(
            $"""SELECT * FROM pending_actions WHERE "Id" = {id} AND "UserId" = {userId} FOR UPDATE""").ToListAsync(ct)).SingleOrDefault();
    }
    public async Task<IReadOnlyDictionary<Guid, PendingAction>> GetActionsAsync(Guid userId, IReadOnlyList<Guid> ids, CancellationToken ct) =>
        await db.Set<PendingAction>().AsNoTracking().Where(x => x.UserId == userId && ids.Contains(x.Id)).ToDictionaryAsync(x => x.Id, ct);
    public Task AddActionAsync(PendingAction action, CancellationToken ct)
    {
        db.Add(action);
        return Task.CompletedTask;
    }
    public async Task SaveAsync(CancellationToken ct) => await db.SaveChangesAsync(ct);
}
public sealed class KnowledgeRepository(LaborDbContext db, ILogger<KnowledgeRepository> logger) : IKnowledgeRepository
{
    public Task<bool> IsActiveAsync(KnowledgeIndex index, CancellationToken ct) =>
        db.Set<KnowledgeDocument>().AnyAsync(x => x.SourceLabel == index.Input.SourceLabel && x.Active &&
            x.ContentHash == index.ContentHash && x.Model == index.Model && x.Dimensions == index.Dimensions &&
            x.Version == index.Input.Version && x.Title == index.Input.Title && x.IsDemo == index.Input.IsDemo, ct);
    public async Task PublishAsync(KnowledgeIndex index, IReadOnlyList<EmbeddedPiece> pieces, CancellationToken ct)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        // Serializes ingestion for this source, including the first publication.
        await db.Database.ExecuteSqlInterpolatedAsync(
            $"SELECT pg_advisory_xact_lock(hashtextextended({index.Input.SourceLabel}, 0))", ct);
        if (await IsActiveAsync(index, ct)) return;
        await db.Set<KnowledgeDocument>().Where(x => x.SourceLabel == index.Input.SourceLabel && x.Active)
            .ExecuteUpdateAsync(x => x.SetProperty(d => d.Active, false), ct);
        var document = new KnowledgeDocument
        {
            SourceLabel = index.Input.SourceLabel,
            Title = index.Input.Title,
            Version = index.Input.Version,
            ContentHash = index.ContentHash,
            Model = index.Model,
            Dimensions = index.Dimensions,
            IsDemo = index.Input.IsDemo,
            Active = true
        };
        db.Add(document);
        db.AddRange(pieces.Select((piece, ordinal) => new KnowledgeChunk
        {
            DocumentId = document.Id,
            Ordinal = ordinal,
            Section = piece.Section,
            Content = piece.Content,
            Embedding = new Vector(piece.Vector)
        }));
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
    }
    public async Task<IReadOnlyList<KnowledgeHit>> SearchAsync(string model, float[] vector, int topK, CancellationToken ct)
    {
        var embedding = new Vector(vector);
        var hits = await (from chunk in db.Set<KnowledgeChunk>()
                      join document in db.Set<KnowledgeDocument>() on chunk.DocumentId equals document.Id
                      where document.Active && document.Model == model && document.Dimensions == vector.Length
                      orderby chunk.Embedding.CosineDistance(embedding)
                      select new KnowledgeHit(new Citation(chunk.Id, document.Title, chunk.Section, document.Version, document.IsDemo),
                          chunk.Content, chunk.Embedding.CosineDistance(embedding))).Take(topK).ToListAsync(ct);
        foreach (var hit in hits)
            logger.LogInformation("RAG {ChunkId} cosine_distance={Distance}", hit.Citation.ChunkId, hit.CosineDistance);
        return hits;
    }
}
