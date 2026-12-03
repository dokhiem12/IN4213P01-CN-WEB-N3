using StudentLabor.Domain;
using StudentLabor.Application.Features.Registrations;

namespace StudentLabor.Application.Features.AI;

public sealed record AiSettings(bool Configured, string EmbeddingModel, int EmbeddingDimensions,
    int TopK, double MaxCosineDistance, int PendingMinutes, int RequestTimeoutSeconds, int MaxToolRounds,
    int MaxInputCharacters, int MaxContextTokens = 32768, int MaxOutputTokens = 800,
    int ReservedContextTokens = 1024);

public sealed record AiTool(string Name, string Description, string Parameters);
public sealed record AiCall(string Id, string Name, string Arguments);
public sealed record AiMessage(string Role, string? Text = null, IReadOnlyList<AiCall>? Calls = null, string? CallId = null);
public sealed record AiReply(string Text, IReadOnlyList<AiCall> Calls);

public interface IAiProvider
{
    Task<AiReply> ChatAsync(IReadOnlyList<AiMessage> messages, IReadOnlyList<AiTool> tools, Guid requestId,
        CancellationToken ct);
    Task<AiReply> StreamChatAsync(IReadOnlyList<AiMessage> messages, IReadOnlyList<AiTool> tools, Guid requestId,
        Func<CancellationToken, Task> onUpdate, CancellationToken ct);
    Task<bool> FlaggedAsync(string text, Guid requestId, CancellationToken ct);
    Task<float[]> EmbedAsync(string text, Guid requestId, CancellationToken ct);
}

public sealed record ConversationDto(Guid Id, DateTimeOffset CreatedAt, DateTimeOffset UpdatedAt);
public sealed record Citation(Guid ChunkId, string Title, string Section, string Version, bool IsDemo);
public sealed record PendingDto(Guid Id, string Type, ActivitySnapshot Activity, DateTimeOffset ExpiresAt, string State);
public sealed record ChatDto(Guid ConversationId, Guid MessageId, string Question, string? Answer,
    IReadOnlyList<Citation> Citations, string? CardsJson, PendingDto? PendingAction, string? ErrorCode, DateTimeOffset CreatedAt);

public interface IAiRepository
{
    Task<Conversation?> GetConversationAsync(Guid userId, Guid id, CancellationToken ct);
    Task<Page<ConversationDto>> ListConversationsAsync(Guid userId, int page, CancellationToken ct);
    Task AddConversationAsync(Conversation conversation, CancellationToken ct);
    Task<Page<ChatTurn>> ListTurnsAsync(Guid conversationId, int page, CancellationToken ct);
    Task<IReadOnlyList<ChatTurn>> GetContextAsync(Guid conversationId, Guid excludedTurn, CancellationToken ct);
    Task AddTurnAsync(ChatTurn turn, CancellationToken ct);
    Task<PendingAction?> GetActionAsync(Guid userId, Guid id, bool lockRow, CancellationToken ct);
    Task<IReadOnlyDictionary<Guid, PendingAction>> GetActionsAsync(Guid userId, IReadOnlyList<Guid> ids, CancellationToken ct);
    Task AddActionAsync(PendingAction action, CancellationToken ct);
    Task SaveAsync(CancellationToken ct);
}

public sealed record KnowledgePiece(string Section, string Content);
public sealed record EmbeddedPiece(string Section, string Content, float[] Vector);
public sealed record KnowledgeInput(string SourceLabel, string Title, string Version, bool IsDemo, string Markdown);
public sealed record KnowledgeHit(Citation Citation, string Content, double CosineDistance);
public sealed record KnowledgeIndex(KnowledgeInput Input, string ContentHash, string Model, int Dimensions);

public interface IKnowledgeRepository
{
    Task<bool> IsActiveAsync(KnowledgeIndex index, CancellationToken ct);
    Task PublishAsync(KnowledgeIndex index, IReadOnlyList<EmbeddedPiece> pieces, CancellationToken ct);
    Task<IReadOnlyList<KnowledgeHit>> SearchAsync(string model, float[] vector, int topK, CancellationToken ct);
}
