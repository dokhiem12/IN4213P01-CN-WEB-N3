namespace StudentLabor.Domain;

/// <summary>Lifecycle of a class registration request (docs/03-dang-ky-theo-lop.md).</summary>
public enum ClassRequestStatus { Draft, Pending, NeedsRevision, Rejected, ActivityCreated }

/// <summary>Preferred part of the day. Start times are DEMO values used for the submission lead time.</summary>
public enum ClassRequestSession { Morning, Afternoon }

public enum ClassRequestAction { Created, Updated, Submitted, RevisionRequested, Rejected, Approved }

/// <summary>
/// Who may self-register for the free and returned slots of an activity created from a class request:
/// nobody, the same class, the same faculty, the whole school, or the class first and then the whole school.
/// </summary>
public enum ClassSupplementScope { None, SameClass, SameFaculty, WholeSchool, ClassPriorityThenSchool }

/// <summary>
/// A class representative's proposal for a new activity with the classmates who already agreed to join.
/// Submitting holds no slot; registrations are created only when an organizer approves and creates the activity.
/// </summary>
public sealed class ClassRegistrationRequest
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public Guid RepresentativeStudentId { get; init; }
    /// <summary>Class and faculty copied from the representative's profile when the request is created.</summary>
    public required string ClassName { get; init; }
    public required string Faculty { get; init; }
    public required string Title { get; set; }
    public DateOnly PreferredDate { get; set; }
    public ClassRequestSession PreferredSession { get; set; }
    /// <summary>Requested work; null means the class is flexible.</summary>
    public WorkCategory? PreferredWork { get; set; }
    /// <summary>Time range the class agreed to, so organizers know when they must ask again.</summary>
    public string? AvailabilityNote { get; set; }
    public string? Note { get; set; }
    public ClassRequestStatus Status { get; set; }
    /// <summary>Reason of the latest revision request or rejection.</summary>
    public string? DecisionReason { get; set; }
    /// <summary>The single activity created from this request.</summary>
    public Guid? ActivityId { get; set; }
    /// <summary>Supplementary registration chosen by the organizer on approval.</summary>
    public ClassSupplementScope? Supplement { get; set; }
    public DateTimeOffset CreatedAt { get; init; }
    public DateTimeOffset UpdatedAt { get; set; }
    public DateTimeOffset? SubmittedAt { get; set; }
    public DateTimeOffset? DecidedAt { get; set; }
    public Guid? DecidedBy { get; set; }

    public bool IsEditable => Status is ClassRequestStatus.Draft or ClassRequestStatus.NeedsRevision;

    /// <summary>DEMO session start times in Vietnam time: morning 07:00, afternoon 13:00.</summary>
    public static TimeOnly SessionStart(ClassRequestSession session) =>
        session == ClassRequestSession.Afternoon ? new(13, 0) : new(7, 0);

    public DateTimeOffset PreferredStartAt =>
        new DateTimeOffset(PreferredDate.ToDateTime(SessionStart(PreferredSession)), LaborCalendar.LocalOffset)
            .ToUniversalTime();
}

public sealed class ClassRequestMember
{
    public Guid RequestId { get; init; }
    public Guid StudentId { get; init; }
    /// <summary>Set on approval: ENROLLED, or the registration rule code that kept this member out.</summary>
    public string? EnrollmentCode { get; set; }

    public const string Enrolled = "ENROLLED";
}

/// <summary>History entry for each save, submission and organizer decision.</summary>
public sealed class ClassRequestEvent
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public Guid RequestId { get; init; }
    public ClassRequestAction Action { get; init; }
    public Guid ActorUserId { get; init; }
    public int MemberCount { get; init; }
    public string? Reason { get; init; }
    public DateTimeOffset At { get; init; }
}
