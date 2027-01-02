namespace StudentLabor.Domain;

public enum UserRole { Student, Admin }
public enum ActivityStatus { Draft, Open, Closed, Completed, Cancelled }
/// <summary>
/// Display phase derived from the stored status and the current time (spec MO_RONG 3.2).
/// It is never persisted; the stored <see cref="ActivityStatus"/> stays the single source of truth.
/// </summary>
public enum ActivityPhase { Draft, Open, RosterLocked, InProgress, AwaitingResults, Completed, Cancelled }
public enum EnrollmentMode { SelfRegistration, Assigned, Mixed }
public enum RegistrationStatus { Registered, Completed, Absent, Cancelled }
public enum AttendanceStatus { Present, Absent }
public enum AttendanceVisitKind { CheckIn, CheckOut }
public enum LocationCheckStatus { Verified, OutOfRange, Unavailable, NotConfigured }
/// <summary>Origin of a session credit. Adjustments and external activities are added with their own workflows.</summary>
public enum CreditSourceKind { ActivityResult, Adjustment }
/// <summary>Work scope of the current process: campus/room cleaning or event support.</summary>
public enum WorkCategory { CampusCleaning, EventSupport }
/// <summary>Physical workload level, independent from gender eligibility.</summary>
public enum WorkIntensity { Light, Heavy, Mixed }
/// <summary>Explicit student gender entered by Admin; never inferred from name.</summary>
public enum StudentGender { Male, Female }
/// <summary>Participant gender eligibility for an activity.</summary>
public enum GenderEligibility { All, MaleOnly, FemaleOnly }
/// <summary>Rain handling of the current process: both cases credit students who were present.</summary>
public enum WeatherCondition { LightRain, HeavyRain }
public enum CompletionStatus { NoPolicy, InProgress, AwaitingCertificate, ReadyForPickup, Collected }
public enum ReductionAction { Set, Removed }

/// <summary>
/// Calendar rules of the current process (DEMO boundaries). Saturday afternoon is reserved for
/// registration handling, session counting and completion certificates, so no activity runs then.
/// </summary>
public static class LaborCalendar
{
    public static readonly TimeSpan LocalOffset = TimeSpan.FromHours(7);
    public const DayOfWeek DefaultReservedDay = DayOfWeek.Saturday;
    public static readonly TimeOnly DefaultReservedFrom = new(13, 0);
    public static readonly TimeOnly DefaultReservedTo = new(17, 0);

    public static bool OverlapsReservedTime(DateTimeOffset start, DateTimeOffset end) =>
        OverlapsReservedTime(start, end, DefaultReservedDay, DefaultReservedFrom, DefaultReservedTo);

    public static bool OverlapsReservedTime(DateTimeOffset start, DateTimeOffset end, DayOfWeek reservedDay,
        TimeOnly reservedFrom, TimeOnly reservedTo)
    {
        var localStart = start.ToOffset(LocalOffset);
        var localEnd = end.ToOffset(LocalOffset);
        for (var day = DateOnly.FromDateTime(localStart.DateTime); day <= DateOnly.FromDateTime(localEnd.DateTime); day = day.AddDays(1))
        {
            if (day.DayOfWeek != reservedDay) continue;
            var from = new DateTimeOffset(day.ToDateTime(reservedFrom), LocalOffset);
            var to = new DateTimeOffset(day.ToDateTime(reservedTo), LocalOffset);
            if (LaborActivity.Overlaps(start, end, from, to)) return true;
        }
        return false;
    }

    /// <summary>A certificate issued today can be collected from the next local day.</summary>
    public static DateTimeOffset NextLocalDay(DateTimeOffset now)
    {
        var local = now.ToOffset(LocalOffset);
        return new DateTimeOffset(local.Date.AddDays(1), LocalOffset).ToUniversalTime();
    }
}

public static class GeoDistance
{
    private const double EarthRadiusMeters = 6_371_000.0;

    /// <summary>Computes great-circle distance in meters using the Haversine formula.</summary>
    public static double MetersBetween(double lat1, double lng1, double lat2, double lng2)
    {
        var dLat = DegreesToRadians(lat2 - lat1);
        var dLng = DegreesToRadians(lng2 - lng1);
        var rLat1 = DegreesToRadians(lat1);
        var rLat2 = DegreesToRadians(lat2);
        var sinLat = Math.Sin(dLat / 2.0);
        var sinLng = Math.Sin(dLng / 2.0);
        var a = sinLat * sinLat + Math.Cos(rLat1) * Math.Cos(rLat2) * sinLng * sinLng;
        var c = 2.0 * Math.Atan2(Math.Sqrt(a), Math.Sqrt(Math.Max(0.0, 1.0 - a)));
        return EarthRadiusMeters * c;
    }

    private static double DegreesToRadians(double degrees) => degrees * (Math.PI / 180.0);
}

public sealed class UserAccount
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public required string Username { get; init; }
    public required string PasswordHash { get; set; }
    public int SessionVersion { get; set; }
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
    public string? Major { get; set; }
    public string? Cohort { get; set; }
    public string? SchoolEmail { get; set; }
    public DateTimeOffset? SchoolEmailVerifiedAt { get; set; }
    public Guid? SchoolEmailVerifiedBy { get; set; }
    public string? Phone { get; set; }
    public StudentGender? Gender { get; set; }
    /// <summary>Class representative granted by an organizer (DEMO: at most one per class). Lost when the class changes.</summary>
    public bool IsClassRepresentative { get; set; }
    /// <summary>Set when staff lock the account, for example after the student has left the school. History stays.</summary>
    public DateTimeOffset? LockedAt { get; set; }
    public string? LockReason { get; set; }
    public DateTimeOffset CreatedAt { get; init; }
    public DateTimeOffset UpdatedAt { get; set; }
}

public sealed class LaborActivity
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public required string Title { get; set; }
    public required string Description { get; set; }
    public required string Location { get; set; }
    public double? Latitude { get; set; }
    public double? Longitude { get; set; }
    public int? AllowedRadiusMeters { get; set; }
    public DateTimeOffset StartAt { get; set; }
    public DateTimeOffset EndAt { get; set; }
    public DateTimeOffset? RegistrationDeadline { get; set; }
    public EnrollmentMode EnrollmentMode { get; set; }
    public string? EligibleFaculty { get; set; }
    public string? EligibleClassName { get; set; }
    /// <summary>During the class priority window only this class may self-register; afterwards the usual eligibility applies.</summary>
    public string? PriorityClassName { get; set; }
    public DateTimeOffset? PriorityUntil { get; set; }

    public bool ReservedForOtherClass(string className, DateTimeOffset now) =>
        PriorityUntil > now && PriorityClassName is not null &&
        !string.Equals(PriorityClassName, className.Trim(), StringComparison.OrdinalIgnoreCase);
    public string? CompletionCriteria { get; set; }
    public int? CreditSessions { get; set; }
    public decimal? CreditHours { get; init; }
    public int Capacity { get; set; }
    public WorkCategory WorkCategory { get; set; }
    public WorkIntensity WorkIntensity { get; set; } = WorkIntensity.Mixed;
    public GenderEligibility GenderEligibility { get; set; } = GenderEligibility.All;
    public ActivityStatus Status { get; set; }
    public Guid CreatedBy { get; init; }
    public DateTimeOffset CreatedAt { get; init; }
    public DateTimeOffset UpdatedAt { get; set; }

    public DateTimeOffset? CancelledAt { get; set; }
    public Guid? CancelledBy { get; set; }
    public string? CancellationReason { get; set; }

    /// <summary>Rain recorded by the organizer; set once and kept with its note.</summary>
    public WeatherCondition? Weather { get; set; }
    public string? WeatherNote { get; set; }
    /// <summary>Set when rain ends the activity before its planned end.</summary>
    public DateTimeOffset? EndedEarlyAt { get; set; }

    /// <summary>Students are listed at the gathering point within 15 minutes of the start; later check-ins are late.</summary>
    public static readonly TimeSpan CheckInGracePeriod = TimeSpan.FromMinutes(15);

    public bool IsPublished => Status != ActivityStatus.Draft;

    public DateTimeOffset EffectiveEndAt => EndedEarlyAt ?? EndAt;

    public bool HasEndedAt(DateTimeOffset now) => now >= EffectiveEndAt;

    public bool IsLateCheckIn(DateTimeOffset? checkedInAt) => IsLateCheckIn(StartAt, checkedInAt);

    public static bool IsLateCheckIn(DateTimeOffset startAt, DateTimeOffset? checkedInAt) =>
        checkedInAt > startAt + CheckInGracePeriod;

    /// <summary>Students may cancel themselves while at least 24 hours remain before the start.</summary>
    public DateTimeOffset SelfCancellationDeadline => SelfCancellationDeadlineFor(StartAt);

    public static DateTimeOffset SelfCancellationDeadlineFor(DateTimeOffset start) => start.AddHours(-24);

    public ActivityPhase PhaseAt(DateTimeOffset now) => Status switch
    {
        ActivityStatus.Draft => ActivityPhase.Draft,
        ActivityStatus.Completed => ActivityPhase.Completed,
        ActivityStatus.Cancelled => ActivityPhase.Cancelled,
        _ when now >= EffectiveEndAt => ActivityPhase.AwaitingResults,
        _ when now >= StartAt => ActivityPhase.InProgress,
        ActivityStatus.Open => ActivityPhase.Open,
        _ => ActivityPhase.RosterLocked
    };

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
    /// <summary>Organizer who removed the student before the activity started; null for self-cancellation.</summary>
    public Guid? RemovedBy { get; set; }
    public string? RemovalReason { get; set; }
    /// <summary>Work area given at the gathering point; inspected before students leave.</summary>
    public string? WorkArea { get; set; }
    /// <summary>Student in charge of the area (class activity officer); stays to finish if the area fails inspection.</summary>
    public bool IsAreaLeader { get; set; }
}

public sealed class Attendance
{
    public Guid RegistrationId { get; init; }
    public AttendanceStatus Status { get; set; }
    public Guid MarkedBy { get; set; }
    public DateTimeOffset MarkedAt { get; set; }
    public DateTimeOffset? CheckedInAt { get; set; }
    public Guid? CheckedInBy { get; set; }
    public double? CheckInLatitude { get; set; }
    public double? CheckInLongitude { get; set; }
    public double? CheckInAccuracyMeters { get; set; }
    public double? CheckInDistanceMeters { get; set; }
    public LocationCheckStatus? CheckInLocationStatus { get; set; }
    public DateTimeOffset? CheckedOutAt { get; set; }
    public Guid? CheckedOutBy { get; set; }
    public double? CheckOutLatitude { get; set; }
    public double? CheckOutLongitude { get; set; }
    public double? CheckOutAccuracyMeters { get; set; }
    public double? CheckOutDistanceMeters { get; set; }
    public LocationCheckStatus? CheckOutLocationStatus { get; set; }
}

public sealed class LaborResult
{
    public Guid RegistrationId { get; init; }
    public decimal? RecognizedSessions { get; init; }
    public string? RecognitionReason { get; init; }
    public decimal? RecognizedHours { get; init; }
    public Guid ConfirmedBy { get; init; }
    public DateTimeOffset ConfirmedAt { get; init; }
    /// <summary>Credited by the rain rule; only these results are removed when the rain record is undone.</summary>
    public bool ByWeather { get; init; }
}

/// <summary>
/// Session ledger (spec MO_RONG 7.1): the single source for every recognized-session total.
/// Each entry points back to exactly one source, so a source can never be counted twice.
/// </summary>
public sealed class SessionCreditEntry
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public Guid StudentId { get; init; }
    public decimal Sessions { get; init; }
    public CreditSourceKind SourceKind { get; init; }
    public Guid SourceId { get; init; }
    public Guid RecordedBy { get; init; }
    public DateTimeOffset RecordedAt { get; init; }
}

/// <summary>
/// Reduced session requirement decided by the labor office after checking submitted evidence.
/// Only a reference to the paper evidence is stored, never a diagnosis.
/// </summary>
public sealed class LaborReduction
{
    public Guid StudentId { get; init; }
    public int RequiredSessions { get; set; }
    public required string EvidenceReference { get; set; }
    public Guid DecidedBy { get; set; }
    public DateTimeOffset DecidedAt { get; set; }
}

/// <summary>Paper completion certificate issued by the labor office; the student submits it to the faculty.</summary>
public sealed class CompletionCertificate
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public Guid StudentId { get; init; }
    public required string Number { get; init; }
    public decimal TotalSessions { get; init; }
    public int RequiredSessions { get; init; }
    public Guid IssuedBy { get; init; }
    public DateTimeOffset IssuedAt { get; init; }
    public DateTimeOffset PickupFrom { get; init; }
    public DateTimeOffset? CollectedAt { get; set; }
    public Guid? CollectedBy { get; set; }
    /// <summary>Revoked before pickup (issued by mistake); the row stays for audit and a new certificate may be issued.</summary>
    public DateTimeOffset? RevokedAt { get; set; }
    public Guid? RevokedBy { get; set; }
    public string? RevocationReason { get; set; }
}

/// <summary>Append-only history of reduction decisions (set or removed) for audit.</summary>
public sealed class LaborReductionDecision
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public Guid StudentId { get; init; }
    public ReductionAction Action { get; init; }
    public int? RequiredSessions { get; init; }
    public string? EvidenceReference { get; init; }
    public Guid DecidedBy { get; init; }
    public DateTimeOffset DecidedAt { get; init; }
}
