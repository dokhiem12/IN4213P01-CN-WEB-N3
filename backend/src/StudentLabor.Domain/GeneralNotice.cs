namespace StudentLabor.Domain;

/// <summary>A short message from organizers to everyone. It belongs to no activity and disappears after its last day.</summary>
public sealed class GeneralNotice
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public required string Title { get; set; }
    public required string Content { get; set; }
    public bool IsPinned { get; set; }
    /// <summary>Last day the notice is shown, in Vietnam time.</summary>
    public DateOnly ExpiresOn { get; set; }
    public required Guid CreatedBy { get; init; }
    public DateTimeOffset CreatedAt { get; init; }
    public DateTimeOffset? UpdatedAt { get; set; }
    /// <summary>Removed notices stay in the database so the audit log can still name them.</summary>
    public DateTimeOffset? RemovedAt { get; set; }
}
