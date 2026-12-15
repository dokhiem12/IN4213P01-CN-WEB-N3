namespace StudentLabor.Domain;

public sealed class StudentFeedback
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public required Guid StudentId { get; init; }
    // Preserve previously submitted student ratings as historical feedback only.
    public Guid? ActivityId { get; private set; }
    public int? Rating { get; private set; }
    public string? Message { get; init; }
    public required DateTimeOffset SubmittedAt { get; init; }
    public string? Reply { get; private set; }
    public Guid? RepliedBy { get; private set; }
    public DateTimeOffset? RepliedAt { get; private set; }

    public bool TryReply(Guid adminId, string reply, DateTimeOffset now)
    {
        if (RepliedAt.HasValue) return false;
        Reply = reply;
        RepliedBy = adminId;
        RepliedAt = now;
        return true;
    }
}
