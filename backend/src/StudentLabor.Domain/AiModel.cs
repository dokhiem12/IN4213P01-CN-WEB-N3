namespace StudentLabor.Domain;

public sealed class Conversation
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public Guid UserId { get; init; }
    public DateTimeOffset CreatedAt { get; init; }
    public DateTimeOffset UpdatedAt { get; set; }
}

public sealed class ChatTurn
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public Guid ConversationId { get; init; }
    public required string Question { get; init; }
    public string? Answer { get; set; }
    public string? Context { get; set; }
    public string? CardsJson { get; set; }
    public string? SourcesJson { get; set; }
    public string? ErrorCode { get; set; }
    public Guid? ActionId { get; set; }
    public DateTimeOffset CreatedAt { get; init; }
}

public enum AiActionState { Pending, Confirmed, Declined }

public sealed class PendingAction
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public Guid UserId { get; init; }
    public Guid ConversationId { get; init; }
    public Guid ActivityId { get; init; }
    public required string SnapshotJson { get; init; }
    public DateTimeOffset ExpiresAt { get; init; }
    public AiActionState State { get; set; }
    public Guid? RegistrationId { get; set; }
    public int? RemainingSlots { get; set; }
}
