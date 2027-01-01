namespace StudentLabor.Domain;

public enum AnnouncementKind
{
    /// <summary>Invites eligible students who have not registered yet.</summary>
    Invitation,
    /// <summary>Message to students who currently hold a slot.</summary>
    Participants,
}

/// <summary>One announcement sent by an organizer; kept to limit repeated messages and to show who sent what.</summary>
public sealed class ActivityAnnouncement
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public required Guid ActivityId { get; init; }
    public AnnouncementKind Kind { get; init; }
    public string? Faculty { get; init; }
    public string? ClassName { get; init; }
    public bool OnlyMissingSessions { get; init; }
    public string? Note { get; init; }
    public int RecipientCount { get; init; }
    public required Guid SentBy { get; init; }
    public DateTimeOffset SentAt { get; init; }
}
