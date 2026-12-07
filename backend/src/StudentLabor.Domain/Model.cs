namespace StudentLabor.Domain;

public enum UserRole { Student, Admin }
public enum ActivityStatus { Draft, Open, Closed, Completed, Cancelled }
public enum EnrollmentMode { SelfRegistration, Assigned, Mixed }
public enum RegistrationStatus { Registered, Completed, Absent, Cancelled }
public enum AttendanceStatus { Present, Absent }
public enum AttendanceVisitKind { CheckIn, CheckOut }

public sealed class UserAccount
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public required string Username { get; init; }
    public required string PasswordHash { get; set; }
    public UserRole Role { get; init; }
    public DateTimeOffset CreatedAt { get; init; }
}

public sealed class Student
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public Guid UserId { get; init; }
    public required string StudentCode { get; init; }
    public required string FullName { get; set; }
    public required string ClassName { get; set; }
    public required string Faculty { get; set; }
    public DateTimeOffset CreatedAt { get; init; }
    public DateTimeOffset UpdatedAt { get; set; }
}

public sealed class LaborActivity
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public required string Title { get; set; }
    public required string Description { get; set; }
    public required string Location { get; set; }
    public DateTimeOffset StartAt { get; set; }
    public DateTimeOffset EndAt { get; set; }
    public DateTimeOffset? RegistrationDeadline { get; set; }
    public EnrollmentMode EnrollmentMode { get; set; }
    public string? EligibleFaculty { get; set; }
    public string? EligibleClassName { get; set; }
    public string? CompletionCriteria { get; set; }
    public int? CreditSessions { get; set; }
    public decimal? CreditHours { get; init; }
    public int Capacity { get; set; }
    public ActivityStatus Status { get; set; }
    public Guid CreatedBy { get; init; }
    public DateTimeOffset CreatedAt { get; init; }
    public DateTimeOffset UpdatedAt { get; set; }

    public DateTimeOffset? CancelledAt { get; set; }
    public Guid? CancelledBy { get; set; }
    public string? CancellationReason { get; set; }

    public bool IsPublished => Status != ActivityStatus.Draft;

    public static bool Overlaps(DateTimeOffset firstStart, DateTimeOffset firstEnd,
        DateTimeOffset secondStart, DateTimeOffset secondEnd) =>
        firstStart < secondEnd && secondStart < firstEnd;
}

public sealed class LaborRegistration
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public Guid ActivityId { get; init; }
    public Guid StudentId { get; init; }
    public RegistrationStatus Status { get; set; }
    public DateTimeOffset RegisteredAt { get; init; }
    public DateTimeOffset? CancelledAt { get; set; }
    public bool CancelledByActivity { get; set; }
    public Guid? AssignedBy { get; init; }
}

public sealed class Attendance
{
    public Guid RegistrationId { get; init; }
    public AttendanceStatus Status { get; set; }
    public Guid MarkedBy { get; set; }
    public DateTimeOffset MarkedAt { get; set; }
    public DateTimeOffset? CheckedInAt { get; set; }
    public Guid? CheckedInBy { get; set; }
    public DateTimeOffset? CheckedOutAt { get; set; }
    public Guid? CheckedOutBy { get; set; }
}

public sealed class LaborResult
{
    public Guid RegistrationId { get; init; }
    public decimal? RecognizedSessions { get; init; }
    public string? RecognitionReason { get; init; }
    public decimal? RecognizedHours { get; init; }
    public Guid ConfirmedBy { get; init; }
    public DateTimeOffset ConfirmedAt { get; init; }
}
