namespace StudentLabor.Domain;

public sealed class PasswordResetRequest
{
    public Guid Id { get; init; }
    public Guid StudentId { get; init; }
    public DateTimeOffset SubmittedAt { get; init; }
    public Guid? IssuedBy { get; private set; }
    public string? CodeHash { get; private set; }
    public DateTimeOffset? ExpiresAt { get; private set; }

    public bool IsActive(DateTimeOffset now) => CodeHash is not null && ExpiresAt > now;

    public void Issue(Guid adminId, string codeHash, DateTimeOffset expiresAt)
    {
        IssuedBy = adminId;
        CodeHash = codeHash;
        ExpiresAt = expiresAt;
    }
}
