namespace StudentLabor.Domain;

public enum NotificationType
{
    // Student notifications
    AssignedToActivity,
    ActivityCancelled,
    ResultConfirmed,
    FeedbackOrReviewReceived,
    CertificateEligible,

    // Admin notifications
    PasswordResetRequested,
    NewFeedbackReceived,
    ActivityAwaitingResults,
    StudentCertificateEligible,

    // Class registration requests
    ClassRequestSubmitted,
    ClassRequestRevisionRequested,
    ClassRequestRejected,
    ClassRequestApproved,
    ClassMemberCancelled,
    ClassRepresentativeChanged,

    // Reminders and corrections (docs/08)
    ActivityReminder,
    ResultCorrected,
    CorrectionSubmitted,

    // Sent by an organizer to chosen students
    ActivityAnnouncement,
}

public sealed class Notification
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public required Guid UserId { get; init; }
    public NotificationType Type { get; init; }
    public required string Title { get; init; }
    public required string Message { get; init; }
    public string? ReferenceType { get; init; }
    public Guid? ReferenceId { get; init; }
    public bool IsRead { get; private set; }
    public DateTimeOffset CreatedAt { get; init; }

    public void MarkAsRead() => IsRead = true;
}
