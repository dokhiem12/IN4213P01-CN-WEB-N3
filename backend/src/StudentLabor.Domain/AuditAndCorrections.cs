namespace StudentLabor.Domain;

/// <summary>Append-only record of an organizer action (docs/08, 8.2).</summary>
public sealed class AuditLog
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public DateTimeOffset At { get; init; }
    public Guid ActorId { get; init; }
    public required string Category { get; init; }
    public required string Action { get; init; }
    public required string TargetType { get; init; }
    public Guid? TargetId { get; init; }
    public string? Reason { get; init; }
}

public enum CorrectionStatus { Pending, Approved, Rejected, Cancelled }

/// <summary>Correction slip for a finalized activity (docs/08, 8.3). The original attendance and result are never overwritten.</summary>
public sealed class AttendanceCorrection
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public Guid ActivityId { get; init; }
    public Guid RegistrationId { get; init; }
    public Guid StudentId { get; init; }
    public AttendanceStatus NewAttendance { get; init; }
    public decimal OldSessions { get; init; }
    public decimal NewSessions { get; init; }
    public required string Reason { get; init; }
    public CorrectionStatus Status { get; set; }
    public Guid CreatedBy { get; init; }
    public DateTimeOffset CreatedAt { get; init; }
    public Guid? DecidedBy { get; set; }
    public DateTimeOffset? DecidedAt { get; set; }
    public string? DecisionReason { get; set; }
}
