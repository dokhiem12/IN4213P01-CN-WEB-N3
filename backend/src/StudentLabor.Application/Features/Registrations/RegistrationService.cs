using StudentLabor.Application.Features.Activities;
using StudentLabor.Application.Features.ClassRequests;
using StudentLabor.Application.Features.Completion;
using StudentLabor.Application.Features.Identity;
using StudentLabor.Application.Features.Notifications;
using StudentLabor.Domain;

namespace StudentLabor.Application.Features.Registrations;

public sealed record ActivitySnapshot(Guid Id, string Title, string Location, DateTimeOffset StartAt,
    DateTimeOffset EndAt, int? CreditSessions, DateTimeOffset? RegistrationDeadline = null,
    EnrollmentMode EnrollmentMode = EnrollmentMode.SelfRegistration, string? CompletionCriteria = null,
    GenderEligibility GenderEligibility = GenderEligibility.All)
{
    public static ActivitySnapshot From(LaborActivity activity) =>
        new(activity.Id, activity.Title, activity.Location, activity.StartAt, activity.EndAt, activity.CreditSessions,
            activity.RegistrationDeadline, activity.EnrollmentMode, activity.CompletionCriteria, activity.GenderEligibility);

    public static ActivitySnapshot From(ActivityDto activity) =>
        new(activity.Id, activity.Title, activity.Location, activity.StartAt, activity.EndAt, activity.CreditSessions,
            activity.RegistrationDeadline, activity.EnrollmentMode, activity.CompletionCriteria, activity.GenderEligibility);
}

public sealed record RegistrationDto(Guid Id, Guid ActivityId, RegistrationStatus Status, int RemainingSlots,
    DateTimeOffset? CancelledAt = null);
public sealed record AssignRegistrationsInput(string?[]? StudentCodes);
public sealed record RemoveRegistrationInput(string? Reason);
public sealed record AssignmentOutcome(string StudentCode, Guid? RegistrationId, string? Code, string? Message);
/// <summary>Notification text sent to newly assigned students in place of the default assignment notice.</summary>
public sealed record AssignmentNotice(string Title, string Message);
public sealed record ParticipationReviewDto(int Rating, string? Comment, DateTimeOffset ReviewedAt);
public sealed record ReviewSummary(int ReviewCount, decimal? AverageRating);
public sealed record AdminStudentHistory(IReadOnlyList<HistoryItem> Items, int PageNumber, bool HasMore,
    int ReviewCount, decimal? AverageRating);
public sealed record HistoryItem
{
    public Guid Id { get; init; }
    public Guid ActivityId { get; init; }
    public required string Title { get; init; }
    public required string Location { get; init; }
    public DateTimeOffset StartAt { get; init; }
    public DateTimeOffset EndAt { get; init; }
    /// <summary>Sessions the activity can credit; <see cref="RecognizedSessions"/> holds what was actually recognized.</summary>
    public int? CreditSessions { get; init; }
    public DateTimeOffset RegisteredAt { get; init; }
    public DateTimeOffset? CancelledAt { get; init; }
    public DateTimeOffset? CancellationDeadline { get; init; }
    public bool CanCancel { get; init; }
    public ParticipationReviewDto? Review { get; init; }
    public bool IsAssigned { get; init; }
    public string? ActivityCancellationReason { get; init; }
    public string? RemovalReason { get; init; }
    public string? WorkArea { get; init; }
    public bool IsLate { get; init; }
    public bool IsAreaLeader { get; init; }
    public RegistrationStatus Status { get; init; }
    public AttendanceStatus? Attendance { get; init; }
    public DateTimeOffset? CheckedInAt { get; init; }
    public DateTimeOffset? CheckedOutAt { get; init; }
    public decimal? RecognizedHours { get; init; }
    public decimal? RecognizedSessions { get; init; }
    public string? RecognitionReason { get; init; }
}
public enum HistoryView { Participations, Completed, Credited, Upcoming }
public sealed record DashboardRegistration(Guid Id, Guid StudentId, string StudentCode, string FullName,
    Guid ActivityId, string Title, DateTimeOffset RegisteredAt, RegistrationStatus Status, bool ZeroCredit);
public sealed record ActivityRegistration(Guid Id, string StudentCode, string FullName, string ClassName,
    DateTimeOffset RegisteredAt, RegistrationStatus Status, AttendanceStatus? Attendance, decimal? RecognizedHours,
    decimal? RecognizedSessions, DateTimeOffset? CancelledAt = null, DateTimeOffset? CheckedInAt = null,
    DateTimeOffset? CheckedOutAt = null, string? RecognitionReason = null, bool IsAssigned = false,
    string? RemovalReason = null, string? WorkArea = null, bool IsLate = false, bool IsAreaLeader = false,
    ParticipationReviewDto? Review = null, bool CanReview = false,
    LocationCheckStatus? CheckInLocationStatus = null, double? CheckInDistanceMeters = null,
    double? CheckInAccuracyMeters = null, LocationCheckStatus? CheckOutLocationStatus = null,
    double? CheckOutDistanceMeters = null, double? CheckOutAccuracyMeters = null, Guid? StudentId = null);
public sealed record StudentDashboard(decimal TotalRecognizedHours, int CompletedCount, int RegistrationCount,
    int UpcomingCount, IReadOnlyList<HistoryItem> Upcoming, decimal TotalRecognizedSessions,
    IReadOnlyList<HistoryItem>? CancelledActivities = null);
public sealed record ActivityPhaseCounts(int Draft, int Open, int RosterLocked, int InProgress,
    int AwaitingResults, int Completed, int Cancelled);
public sealed record AdminDashboard(int StudentCount, int ActivityCount, int RegistrationCount, int CompletedCount,
    IReadOnlyList<ActivityDto> RecentActivities, int AwaitingResultsCount = 0, int AwaitingCertificateCount = 0,
    ActivityPhaseCounts? PhaseCounts = null);
public sealed record ResultsDto(decimal TotalRecognizedHours, int CompletedCount, Page<HistoryItem> Results,
    decimal TotalRecognizedSessions);
public sealed record LaborProgressPolicy(int? DemoRequiredSessions);
public sealed record LaborProgress(decimal TotalRecognizedSessions, int CompletedCount,
    int? RequiredSessions, decimal? RemainingSessions, bool IsDemo, int? StandardRequiredSessions = null,
    bool IsReduced = false, CompletionStatus Status = CompletionStatus.NoPolicy, CertificateDto? Certificate = null,
    ReductionDto? Reduction = null);

public interface IRegistrationRepository
{
    Task<bool> StudentExistsAsync(Guid studentId, CancellationToken ct);
    Task<bool> LockStudentAsync(Guid studentId, CancellationToken ct);
    Task<IReadOnlyList<Student>> LockStudentsByCodesAsync(string[] codes, CancellationToken ct);
    Task<bool> AlreadyRegisteredAsync(Guid activityId, Guid studentId, CancellationToken ct);
    Task<bool> HasCancellationNoticeAsync(Guid activityId, Guid studentId, CancellationToken ct);
    Task<bool> WasRemovedAsync(Guid activityId, Guid studentId, CancellationToken ct);
    Task<Guid?> FindRegistrationStudentAsync(Guid activityId, Guid registrationId, CancellationToken ct);
    Task<bool> ScheduleConflictAsync(Guid studentId, DateTimeOffset start, DateTimeOffset end,
        DateTimeOffset now, CancellationToken ct);
    Task AddRegistrationAsync(LaborRegistration registration, CancellationToken ct);
    Task<Page<HistoryItem>> HistoryAsync(Guid studentId, RegistrationStatus? status, int page,
        DateTimeOffset? from, DateTimeOffset? to, CancellationToken ct, HistoryView? view, DateTimeOffset now);
    Task<Page<DashboardRegistration>> DashboardRegistrationsAsync(bool completedOnly, int page, CancellationToken ct);
    Task<Page<HistoryItem>> ReviewedHistoryAsync(Guid studentId, RegistrationStatus? status, int page, CancellationToken ct);
    Task<ReviewSummary> ReviewSummaryAsync(Guid studentId, CancellationToken ct);
    Task<Page<ActivityRegistration>> ActivityRegistrationsAsync(Guid activityId, int page, DateTimeOffset? checkedInAfter,
        CancellationToken ct);
    Task<LaborRegistration?> FindRegistrationAsync(Guid activityId, Guid id, CancellationToken ct);
    Task<LaborRegistration?> FindActiveRegistrationAsync(Guid activityId, Guid studentId, CancellationToken ct);
    Task<Attendance?> FindAttendanceAsync(Guid registrationId, CancellationToken ct);
    Task<IReadOnlyList<LaborRegistration>> FindUnrecordedRegistrationsAsync(Guid activityId, CancellationToken ct);
    Task<IReadOnlyList<LaborRegistration>> FindPresentWithoutResultAsync(Guid activityId, CancellationToken ct);
    Task<IReadOnlyList<LaborRegistration>> FindRegistrationsAsync(Guid activityId, IReadOnlyCollection<Guid> ids,
        CancellationToken ct);
    Task<IReadOnlyList<LaborRegistration>> FindByWorkAreaAsync(Guid activityId, string workArea, CancellationToken ct);
    Task<IReadOnlyList<(LaborRegistration Registration, LaborResult Result)>> FindWeatherResultsAsync(Guid activityId,
        CancellationToken ct);
    Task<bool> AnyActiveCertificateAsync(IReadOnlyCollection<Guid> studentIds, CancellationToken ct);
    Task RemoveResultAsync(LaborResult result, CancellationToken ct);
    Task RemoveCreditAsync(CreditSourceKind kind, Guid sourceId, CancellationToken ct);
    /// <summary>Writes pending changes inside the current transaction, so later updates see them (ordered unique rows).</summary>
    Task FlushAsync(CancellationToken ct);
    Task<LaborResult?> FindResultAsync(Guid registrationId, CancellationToken ct);
    Task AddAttendanceAsync(Attendance attendance, CancellationToken ct);
    Task RemoveAttendanceAsync(Attendance attendance, CancellationToken ct);
    Task AddResultAsync(LaborResult result, CancellationToken ct);
    Task AddCreditAsync(SessionCreditEntry entry, CancellationToken ct);
    Task<StudentDashboard> StudentDashboardAsync(Guid studentId, DateTimeOffset now, CancellationToken ct);
    Task<AdminDashboard> AdminDashboardAsync(DateTimeOffset now, CancellationToken ct);
}

public static class RegistrationRules
{
    public static string? ActivityBlock(ActivityStatus status, DateTimeOffset start, int capacity,
        int count, DateTimeOffset now, DateTimeOffset? registrationDeadline = null,
        EnrollmentMode enrollmentMode = EnrollmentMode.SelfRegistration)
    {
        if (status == ActivityStatus.Cancelled) return "ACTIVITY_CANCELLED";
        if (status != ActivityStatus.Open) return "REGISTRATION_CLOSED";
        if (now >= start) return "ACTIVITY_STARTED";
        if (enrollmentMode == EnrollmentMode.Assigned) return "ASSIGNMENT_ONLY";
        if (now >= registrationDeadline) return "REGISTRATION_DEADLINE_PASSED";
        return count >= capacity ? "ACTIVITY_FULL" : null;
    }

    public static string? AssignmentBlock(LaborActivity activity, DateTimeOffset now)
    {
        if (activity.Status == ActivityStatus.Cancelled) return "ACTIVITY_CANCELLED";
        if (activity.Status != ActivityStatus.Open) return "REGISTRATION_CLOSED";
        if (now >= activity.StartAt) return "ACTIVITY_STARTED";
        return activity.EnrollmentMode == EnrollmentMode.SelfRegistration ? "ASSIGNMENT_NOT_ALLOWED" : null;
    }

    public static string? GenderBlock(GenderEligibility eligibility, StudentGender? gender) => eligibility switch
    {
        GenderEligibility.MaleOnly when gender is null => "GENDER_PROFILE_MISSING",
        GenderEligibility.FemaleOnly when gender is null => "GENDER_PROFILE_MISSING",
        GenderEligibility.MaleOnly when gender != StudentGender.Male => "GENDER_NOT_ELIGIBLE",
        GenderEligibility.FemaleOnly when gender != StudentGender.Female => "GENDER_NOT_ELIGIBLE",
        _ => null
    };

    public static AppException Error(string code) => code switch
    {
        "ACTIVITY_STARTED" => Started(),
        "ACTIVITY_CANCELLED" => new(code, "Đợt lao động đã bị hủy."),
        "REGISTRATION_CLOSED" => new(code, "Đợt hiện không nhận đăng ký."),
        "REGISTRATION_DEADLINE_PASSED" => new(code, "Đợt đã hết hạn đăng ký."),
        "ASSIGNMENT_ONLY" => new(code, "Đợt này nhận sinh viên qua danh sách do cán bộ gán."),
        "ASSIGNMENT_NOT_ALLOWED" => new(code, "Cách nhận danh sách của đợt chỉ cho phép sinh viên tự đăng ký."),
        "PARTICIPANT_NOT_ELIGIBLE" => new(code, "Sinh viên không thuộc khoa hoặc lớp được nhận vào đợt."),
        "STUDENT_LOCKED" => new(code, "Tài khoản sinh viên đang bị khóa."),
        "GENDER_PROFILE_MISSING" => new(code, "Hồ sơ của bạn chưa có thông tin giới tính. Vui lòng liên hệ Admin để cập nhật hồ sơ."),
        "GENDER_NOT_ELIGIBLE" => new(code, "Bạn không thuộc đối tượng giới tính được đăng ký đợt này."),
        "ALREADY_REGISTERED" => new(code, "Bạn đã đăng ký đợt này."),
        "REMOVED_BY_ORGANIZER" => new(code, "Ban tổ chức đã loại bạn khỏi đợt này nên không thể tự đăng ký lại."),
        "REGISTRATION_NOT_REMOVED" => new(code, "Chỉ khôi phục được đăng ký đã bị ban tổ chức loại."),
        "ACTIVITY_FULL" => new(code, "Đợt lao động đã hết chỗ."),
        "SCHEDULE_CONFLICT" => new(code, "Đợt này trùng lịch với một đợt bạn đã đăng ký."),
        "CLASS_PRIORITY_WINDOW" => new(code,
            "Đợt đang trong thời gian ưu tiên lớp đề nghị tổ chức. Bạn đăng ký được khi hết thời gian ưu tiên nếu còn chỗ."),
        _ => throw new ArgumentOutOfRangeException(nameof(code))
    };

    /// <summary>
    /// Same rules as <see cref="Error"/>, worded for someone acting on a student's behalf (Admin, class representative),
    /// so the message never calls the reader "bạn" when the problem is with the student.
    /// </summary>
    public static AppException ErrorForStaff(string code) => code switch
    {
        "GENDER_PROFILE_MISSING" => new(code, "Hồ sơ sinh viên chưa có thông tin giới tính. Cần cập nhật hồ sơ trước."),
        "GENDER_NOT_ELIGIBLE" => new(code, "Sinh viên không thuộc đối tượng giới tính của đợt này."),
        "ALREADY_REGISTERED" => new(code, "Sinh viên đã đăng ký đợt này."),
        "SCHEDULE_CONFLICT" => new(code, "Đợt này trùng lịch với một đợt sinh viên đã đăng ký."),
        _ => Error(code)
    };

    public static AppException Started() => new("ACTIVITY_STARTED", "Đợt lao động đã bắt đầu.");
    public static AppException NotEnded() => new("ACTIVITY_NOT_ENDED", "Đợt lao động chưa kết thúc.");

    public static DateTimeOffset CancellationDeadline(DateTimeOffset start) => LaborActivity.SelfCancellationDeadlineFor(start);
}

public sealed class RegistrationService(ActivityService activities, IActivityRepository activityRepository,
    IRegistrationRepository repository, ILaborResultsReader results, IdentityService identity,
    ITransaction transaction, TimeProvider clock, CompletionService completion,
    NotificationService? notifications = null, IClassRequestActivityReader? classRequests = null)
{
    public async Task<Page<ActivityDto>> ListForStudentAsync(Guid userId, ActivityFilter filter, CancellationToken ct)
    {
        var student = await identity.RequireStudentAsync(userId, ct);
        return await activities.ListAsync(filter, true, false, ct, viewer: new StudentViewerContext(student.Gender));
    }

    public async Task<Page<ActivityDto>> AvailableActivitiesAsync(Guid userId, ActivityFilter filter, CancellationToken ct)
    {
        var student = await identity.RequireStudentAsync(userId, ct);
        return await activities.ListAsync(filter, true, true, ct, student.Id, new StudentViewerContext(student.Gender));
    }

    public async Task<ActivityDto> GetDetailsAsync(Guid userId, Guid activityId, CancellationToken ct)
    {
        var student = await identity.RequireStudentAsync(userId, ct);
        var activity = await activities.RequireAsync(activityId, true, false, ct);
        var count = await activityRepository.CountRegistrationsAsync(activityId, ct);
        var now = clock.GetUtcNow();
        var reason = await GetBlockAsync(activity, student.Id, student.ClassName, student.Gender, count, now, ct);
        var details = ActivityService.Describe(activity, count, now) with { RegistrationBlockCode = reason };
        if (details.CancellationReason is not null && !await repository.HasCancellationNoticeAsync(activityId, student.Id, ct))
            details = details with { CancellationReason = null };
        return details;
    }

    public Task<RegistrationDto> RegisterAsync(Guid userId, Guid activityId, CancellationToken ct,
        ActivitySnapshot? expected = null) =>
        transaction.RunAsync(async token =>
        {
            var student = await identity.RequireStudentAsync(userId, token);
            if (!await repository.LockStudentAsync(student.Id, token)) throw AppException.Forbidden();
            var activity = await activities.RequireAsync(activityId, true, true, token);
            if (expected is not null && ActivitySnapshot.From(activity) != expected)
                throw new AppException("ACTIVITY_CHANGED", "Thông tin đợt đã thay đổi. Hãy yêu cầu xác nhận mới.");

            var count = await activityRepository.CountRegistrationsAsync(activityId, token);
            var now = clock.GetUtcNow();
            var reason = await GetBlockAsync(activity, student.Id, student.ClassName, student.Gender, count, now, token);
            if (reason is not null) throw RegistrationRules.Error(reason);
            var registration = await AddAsync(activityId, student.Id, now, null, token);
            return new RegistrationDto(registration.Id, activityId, registration.Status, activity.Capacity - count - 1);
        }, ct);

    public Task<IReadOnlyList<AssignmentOutcome>> AssignAsync(Guid adminId, Guid activityId,
        AssignRegistrationsInput input, CancellationToken ct, AssignmentNotice? notice = null)
    {
        const int maxBatchSize = 200;
        if (input.StudentCodes is not { Length: >= 1 and <= maxBatchSize } codes)
            throw AppException.Invalid(new() { ["studentCodes"] = [$"Nhập danh sách từ 1 đến {maxBatchSize} mã sinh viên."] });

        var normalized = codes.Select(code => code?.Trim().ToUpperInvariant() ?? "").ToArray();
        var lookupCodes = normalized.Where(code => code.Length is >= 1 and <= 40).Distinct().ToArray();
        return transaction.RunAsync<IReadOnlyList<AssignmentOutcome>>(async token =>
        {
            var students = (await repository.LockStudentsByCodesAsync(lookupCodes, token))
                .ToDictionary(student => student.StudentCode);
            var activity = await activities.RequireAsync(activityId, false, true, token);
            var now = clock.GetUtcNow();
            if (RegistrationRules.AssignmentBlock(activity, now) is { } blocked)
                throw RegistrationRules.Error(blocked);

            var count = await activityRepository.CountRegistrationsAsync(activityId, token);
            var visitedCodes = new HashSet<string>();
            var outcomes = new List<AssignmentOutcome>(normalized.Length);
            var assignedStudentIds = new List<Guid>();
            foreach (var code in normalized)
            {
                if (code.Length is < 1 or > 40)
                    outcomes.Add(new(code, null, "INVALID_STUDENT_CODE", "Mã sinh viên phải có từ 1 đến 40 ký tự."));
                else if (!visitedCodes.Add(code))
                    outcomes.Add(new(code, null, "INPUT_DUPLICATE", "Mã này đã xuất hiện trong danh sách vừa nhập."));
                else if (!students.TryGetValue(code, out var student))
                    outcomes.Add(new(code, null, "STUDENT_NOT_FOUND", "Không tìm thấy sinh viên theo mã này."));
                else if (student.LockedAt is not null)
                    outcomes.Add(new(code, null, "STUDENT_LOCKED", RegistrationRules.Error("STUDENT_LOCKED").Message));
                else if (await GetParticipantBlockAsync(activity, student.Id, count, now, token, student.Gender, true) is { } reason)
                    outcomes.Add(new(code, null, reason, RegistrationRules.ErrorForStaff(reason).Message));
                else
                {
                    var registration = await AddAsync(activityId, student.Id, now, adminId, token);
                    count++;
                    assignedStudentIds.Add(student.Id);
                    outcomes.Add(new(code, registration.Id, null, null));
                }
            }
            if (notifications is not null && assignedStudentIds.Count > 0)
            {
                await notifications.NotifyStudentsAsync(
                    assignedStudentIds,
                    NotificationType.AssignedToActivity,
                    notice?.Title ?? "Bạn được gán vào đợt lao động",
                    notice?.Message ?? $"Cán bộ đã gán bạn tham gia đợt \"{activity.Title}\".",
                    "activity",
                    activity.Id,
                    token);
            }
            return outcomes;
        }, ct);
    }

    public Task<RegistrationDto> CancelAsync(Guid userId, Guid activityId, Guid registrationId, CancellationToken ct) =>
        transaction.RunAsync(async token =>
        {
            var student = await identity.RequireStudentAsync(userId, token);
            if (!await repository.LockStudentAsync(student.Id, token)) throw AppException.Forbidden();
            var activity = await activities.RequireAsync(activityId, true, true, token);
            var registration = await RequireOwnedRegistrationAsync(student.Id, activityId, registrationId, token);

            var count = await activityRepository.CountRegistrationsAsync(activityId, token);
            if (registration.Status == RegistrationStatus.Cancelled)
                return new RegistrationDto(registration.Id, activityId, registration.Status,
                    activity.Capacity - count, registration.CancelledAt);
            if (registration.Status != RegistrationStatus.Registered)
                throw new AppException("REGISTRATION_CANCELLATION_LOCKED", "Đăng ký này không thể tự hủy.");

            var now = clock.GetUtcNow();
            if (now > RegistrationRules.CancellationDeadline(activity.StartAt))
                throw new AppException("REGISTRATION_CANCELLATION_DEADLINE_PASSED",
                    "Chỉ có thể tự hủy khi còn ít nhất 24 giờ trước giờ bắt đầu.");

            registration.Status = RegistrationStatus.Cancelled;
            registration.CancelledAt = now;
            var remaining = activity.Capacity - count + 1;
            await NotifyClassCancellationAsync(activity, student, count - 1, token);
            return new RegistrationDto(registration.Id, activityId, registration.Status, remaining, now);
        }, ct);

    /// <summary>For an activity created from a class request, the representative and organizers learn about each self-cancellation.</summary>
    private async Task NotifyClassCancellationAsync(LaborActivity activity, Student student, int holding, CancellationToken ct)
    {
        if (notifications is null || classRequests is null) return;
        if (await classRequests.FindByActivityAsync(activity.Id, ct) is not { } owner) return;
        var message = $"{student.FullName} ({student.StudentCode}, lớp {student.ClassName}) đã tự hủy đăng ký đợt " +
            $"\"{activity.Title}\". Hiện còn {holding}/{activity.Capacity} người giữ suất.";
        await notifications.NotifyUserAsync(owner.RepresentativeUserId, NotificationType.ClassMemberCancelled,
            "Thành viên lớp hủy đăng ký", message, "class-request", owner.RequestId, ct);
        await notifications.NotifyAdminsAsync(NotificationType.ClassMemberCancelled, "Thành viên lớp hủy đăng ký",
            message, "activity", activity.Id, ct);
    }

    /// <summary>
    /// Organizer removes a student before the activity starts. The slot is returned, the reason is kept for
    /// the student's history, and the student can no longer self-register for this activity.
    /// </summary>
    public async Task<RegistrationDto> RemoveAsync(Guid adminId, Guid activityId, Guid registrationId,
        RemoveRegistrationInput input, CancellationToken ct)
    {
        var validation = new InputValidation();
        var reason = validation.Required(input.Reason, 1000, "reason");
        validation.Check();

        return await transaction.RunAsync(async token =>
        {
            var studentId = await repository.FindRegistrationStudentAsync(activityId, registrationId, token)
                ?? throw AppException.Missing("REGISTRATION_NOT_FOUND", "Không tìm thấy đăng ký thuộc đợt này.");
            // Same lock order as registration and self-cancellation: student, then activity. The tracked
            // registration is loaded only after both locks so its state cannot be stale.
            await repository.LockStudentAsync(studentId, token);
            var activity = await activities.RequireAsync(activityId, false, true, token);
            var registration = await repository.FindRegistrationAsync(activityId, registrationId, token)
                ?? throw AppException.Missing("REGISTRATION_NOT_FOUND", "Không tìm thấy đăng ký thuộc đợt này.");
            var count = await activityRepository.CountRegistrationsAsync(activityId, token);
            if (registration.Status == RegistrationStatus.Cancelled)
            {
                if (registration.RemovedBy is null || registration.RemovalReason != reason)
                    throw new AppException("REGISTRATION_ALREADY_CANCELLED", "Đăng ký này đã được hủy trước đó.");
                return new RegistrationDto(registration.Id, activityId, registration.Status,
                    activity.Capacity - count, registration.CancelledAt);
            }

            var now = clock.GetUtcNow();
            if (activity.Status is ActivityStatus.Completed or ActivityStatus.Cancelled)
                throw new AppException("REGISTRATION_REMOVAL_LOCKED", "Đợt đã chốt hoặc đã hủy.");
            if (now >= activity.StartAt)
                throw new AppException("ACTIVITY_STARTED",
                    "Đợt đã bắt đầu. Hãy ghi nhận tham gia bằng điểm danh thay vì loại sinh viên.");
            if (registration.Status != RegistrationStatus.Registered)
                throw new AppException("REGISTRATION_REMOVAL_LOCKED", "Không thể loại đăng ký này.");

            registration.Status = RegistrationStatus.Cancelled;
            registration.CancelledAt = now;
            registration.RemovedBy = adminId;
            registration.RemovalReason = reason;
            return new RegistrationDto(registration.Id, activityId, registration.Status,
                activity.Capacity - count + 1, now);
        }, ct);
    }

    /// <summary>
    /// Undoes an organizer removal before the activity starts by creating a new organizer-made registration.
    /// The removed row stays as history. Capacity, eligibility, duplicates and schedule are checked again.
    /// </summary>
    public Task<RegistrationDto> RestoreAsync(Guid adminId, Guid activityId, Guid registrationId, CancellationToken ct) =>
        transaction.RunAsync(async token =>
        {
            var studentId = await repository.FindRegistrationStudentAsync(activityId, registrationId, token)
                ?? throw AppException.Missing("REGISTRATION_NOT_FOUND", "Không tìm thấy đăng ký thuộc đợt này.");
            await repository.LockStudentAsync(studentId, token);
            var activity = await activities.RequireAsync(activityId, false, true, token);
            var removed = await repository.FindRegistrationAsync(activityId, registrationId, token)
                ?? throw AppException.Missing("REGISTRATION_NOT_FOUND", "Không tìm thấy đăng ký thuộc đợt này.");
            if (removed.RemovedBy is null) throw RegistrationRules.Error("REGISTRATION_NOT_REMOVED");

            var now = clock.GetUtcNow();
            if (activity.Status is ActivityStatus.Draft or ActivityStatus.Completed or ActivityStatus.Cancelled)
                throw new AppException("REGISTRATION_RESTORE_LOCKED", "Đợt đã chốt hoặc đã hủy.");
            if (now >= activity.StartAt) throw RegistrationRules.Started();
            if ((await identity.FindAsync(studentId, token)).LockedAt is not null)
                throw RegistrationRules.Error("STUDENT_LOCKED");
            var count = await activityRepository.CountRegistrationsAsync(activityId, token);
            if (await GetParticipantBlockAsync(activity, studentId, count, now, token) is { } reason)
                throw RegistrationRules.ErrorForStaff(reason);

            var registration = await AddAsync(activityId, studentId, now, adminId, token);
            return new RegistrationDto(registration.Id, activityId, registration.Status, activity.Capacity - count - 1);
        }, ct);

    public async Task<RegistrationDto> GetRegistrationAsync(Guid userId, Guid activityId, Guid registrationId,
        CancellationToken ct)
    {
        var student = await identity.RequireStudentAsync(userId, ct);
        var registration = await RequireOwnedRegistrationAsync(student.Id, activityId, registrationId, ct);
        var activity = await activities.RequireAsync(activityId, true, false, ct);
        var count = await activityRepository.CountRegistrationsAsync(activityId, ct);
        return new RegistrationDto(registration.Id, activityId, registration.Status, activity.Capacity - count,
            registration.CancelledAt);
    }

    public async Task<Page<HistoryItem>> MyHistoryAsync(Guid userId, RegistrationStatus? status, int page,
        DateOnly? from, DateOnly? to, CancellationToken ct, HistoryView? view = null)
    {
        if (view.HasValue && !Enum.IsDefined(view.Value))
            throw AppException.Invalid(new() { ["view"] = ["Bộ lọc không hợp lệ."] });
        if (status.HasValue && !Enum.IsDefined(status.Value))
            throw AppException.Invalid(new() { ["status"] = ["Trạng thái không hợp lệ."] });
        var (start, end) = VietnamTime.Filter(from, to);
        var student = await identity.RequireStudentAsync(userId, ct);
        var now = clock.GetUtcNow();
        var history = await repository.HistoryAsync(student.Id, status, page, start, end, ct, view, now);
        return history with
        {
            Items = history.Items.Select(item =>
            {
                var isLate = item.CheckedInAt > item.StartAt + LaborActivity.CheckInGracePeriod;
                if (item.Status != RegistrationStatus.Registered)
                    return isLate == item.IsLate ? item : item with { IsLate = isLate };
                var deadline = RegistrationRules.CancellationDeadline(item.StartAt);
                return item with { CancellationDeadline = deadline, CanCancel = now <= deadline, IsLate = isLate };
            }).ToArray()
        };
    }

    public async Task<AdminStudentHistory> AdminHistoryAsync(Guid studentId, RegistrationStatus? status, int page,
        CancellationToken ct, bool reviewedOnly = false)
    {
        if (status.HasValue && !Enum.IsDefined(status.Value))
            throw AppException.Invalid(new() { ["status"] = ["Trạng thái không hợp lệ."] });
        if (!await repository.StudentExistsAsync(studentId, ct))
            throw AppException.Missing("STUDENT_NOT_FOUND", "Không tìm thấy sinh viên.");

        var history = reviewedOnly
            ? await repository.ReviewedHistoryAsync(studentId, status, page, ct)
            : await repository.HistoryAsync(studentId, status, page, null, null, ct, null, clock.GetUtcNow());
        var summary = await repository.ReviewSummaryAsync(studentId, ct);
        var items = history.Items.Select(item => item with
        {
            IsLate = LaborActivity.IsLateCheckIn(item.StartAt, item.CheckedInAt)
        }).ToArray();
        return new(items, history.PageNumber, history.HasMore, summary.ReviewCount, summary.AverageRating);
    }

    public async Task<Page<ActivityRegistration>> ForActivityAsync(Guid activityId, int page, CancellationToken ct,
        bool lateOnly = false)
    {
        var activity = await activities.RequireAsync(activityId, false, false, ct);
        var rows = await repository.ActivityRegistrationsAsync(activityId, page,
            lateOnly ? activity.StartAt + LaborActivity.CheckInGracePeriod : null, ct);
        return rows with
        {
            Items = rows.Items.Select(x => x with
            {
                IsLate = activity.IsLateCheckIn(x.CheckedInAt),
                CanReview = x.Review is null && ParticipationReview.CanReview(activity.Status, x.Status)
            }).ToArray()
        };
    }

    public async Task<LaborTotals> MyTotalsAsync(Guid userId, CancellationToken ct) =>
        await results.GetTotalsAsync((await identity.RequireStudentAsync(userId, ct)).Id, ct);

    public Task<LaborProgress> MyProgressAsync(Guid userId, CancellationToken ct) => completion.ForUserAsync(userId, ct);

    public async Task<ResultsDto> MyResultsAsync(Guid userId, int page, CancellationToken ct)
    {
        var totals = await MyTotalsAsync(userId, ct);
        var history = await MyHistoryAsync(userId, RegistrationStatus.Completed, page, null, null, ct);
        return new(totals.TotalRecognizedHours, totals.CompletedCount, history, totals.TotalRecognizedSessions);
    }

    public async Task<StudentDashboard> StudentDashboardAsync(Guid userId, CancellationToken ct) =>
        await repository.StudentDashboardAsync((await identity.RequireStudentAsync(userId, ct)).Id, clock.GetUtcNow(), ct);

    public Task<Page<DashboardRegistration>> DashboardRegistrationsAsync(bool completedOnly, int page, CancellationToken ct) =>
        repository.DashboardRegistrationsAsync(completedOnly, page, ct);

    public async Task<AdminDashboard> AdminDashboardAsync(CancellationToken ct) =>
        (await repository.AdminDashboardAsync(clock.GetUtcNow(), ct)) with
        {
            AwaitingCertificateCount = await completion.CountAwaitingAsync(ct)
        };

    private async Task<LaborRegistration> RequireOwnedRegistrationAsync(Guid studentId, Guid activityId,
        Guid registrationId, CancellationToken ct)
    {
        var registration = await repository.FindRegistrationAsync(activityId, registrationId, ct);
        if (registration is null || registration.StudentId != studentId)
            throw AppException.Missing("REGISTRATION_NOT_FOUND", "Không tìm thấy đăng ký.");
        return registration;
    }

    /// <summary>Self-registration checks. Assignment skips the class priority window because the organizer chooses the list.</summary>
    private async Task<string?> GetBlockAsync(LaborActivity activity, Guid studentId, string className,
        StudentGender? studentGender, int count, DateTimeOffset now, CancellationToken ct)
    {
        var reason = RegistrationRules.ActivityBlock(activity.Status, activity.StartAt, activity.Capacity, count, now,
            activity.RegistrationDeadline, activity.EnrollmentMode);
        if (reason is not null && reason != "ACTIVITY_FULL") return reason;
        var participant = await GetParticipantBlockAsync(activity, studentId, count, now, ct, studentGender, true);
        if (participant == "ALREADY_REGISTERED") return participant;
        if (activity.ReservedForOtherClass(className, now)) return "CLASS_PRIORITY_WINDOW";
        return await repository.WasRemovedAsync(activity.Id, studentId, ct) ? "REMOVED_BY_ORGANIZER" : participant;
    }

    private async Task<string?> GetParticipantBlockAsync(LaborActivity activity, Guid studentId,
        int count, DateTimeOffset now, CancellationToken ct,
        StudentGender? studentGender = null, bool hasStudentGender = false)
    {
        if (await repository.AlreadyRegisteredAsync(activity.Id, studentId, ct)) return "ALREADY_REGISTERED";
        if (hasStudentGender && RegistrationRules.GenderBlock(activity.GenderEligibility, studentGender) is { } genderReason)
            return genderReason;
        if ((activity.EligibleFaculty is not null || activity.EligibleClassName is not null ||
             (!hasStudentGender && activity.GenderEligibility != GenderEligibility.All)) &&
            !await activityRepository.IsEligibleAsync(activity.Id, studentId, ct))
            return "PARTICIPANT_NOT_ELIGIBLE";
        if (count >= activity.Capacity) return "ACTIVITY_FULL";
        return await repository.ScheduleConflictAsync(studentId, activity.StartAt, activity.EndAt, now, ct)
            ? "SCHEDULE_CONFLICT" : null;
    }

    private async Task<LaborRegistration> AddAsync(Guid activityId, Guid studentId, DateTimeOffset now, Guid? assignedBy,
        CancellationToken ct)
    {
        var registration = new LaborRegistration
        {
            ActivityId = activityId,
            StudentId = studentId,
            RegisteredAt = now,
            AssignedBy = assignedBy
        };
        await repository.AddRegistrationAsync(registration, ct);
        return registration;
    }
}
