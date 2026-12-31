namespace StudentLabor.Domain;

// Historical requests only. Self-registration and approval are disabled.
public sealed class StudentSignup
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public required string StudentCode { get; init; }
    public required string FullName { get; init; }
    public required string ClassName { get; init; }
    public required string Faculty { get; init; }
    public required string Email { get; init; }
    public required string PasswordHash { get; init; }
    public DateTimeOffset SubmittedAt { get; init; }
}
