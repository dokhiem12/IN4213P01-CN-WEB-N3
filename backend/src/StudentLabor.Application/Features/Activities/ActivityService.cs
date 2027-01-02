using StudentLabor.Application.Features.Catalog;
using StudentLabor.Application.Features.ClassRequests;
using StudentLabor.Application.Features.Notifications;
using StudentLabor.Application.Features.Registrations;
using StudentLabor.Domain;

namespace StudentLabor.Application.Features.Activities;

public sealed record ActivityInput(string? Title, string? Description, string? Location, DateTimeOffset? StartAt,
    DateTimeOffset? EndAt, int? CreditSessions, int Capacity, DateTimeOffset? RegistrationDeadline = null,
    EnrollmentMode? EnrollmentMode = null, string? EligibleFaculty = null, string? EligibleClassName = null,
    string? CompletionCriteria = null, WorkCategory? WorkCategory = null,
    WorkIntensity? WorkIntensity = null, GenderEligibility? GenderEligibility = null,
    double? Latitude = null, double? Longitude = null, int? AllowedRadiusMeters = null);
public sealed record ActivityFilter(string? Search = null, ActivityStatus? Status = null,
    DateOnly? From = null, DateOnly? To = null, int Page = 1, ActivityPhase? Phase = null);
public sealed record LegacySessionCreditInput(int? CreditSessions);
public sealed record CancelActivityInput(string? Reason);
public sealed record OpenActivityCounts(int Open, int Available);
public sealed record ActivityDto(Guid Id, string Title, string Description, string Location, DateTimeOffset StartAt,
    DateTimeOffset EndAt, decimal? CreditHours, int Capacity, int RegisteredCount, int RemainingSlots,
    ActivityStatus Status, bool CanRegisterByActivityState, string? RegistrationBlockCode, DateTimeOffset ObservedAt,
    int? CreditSessions, DateTimeOffset? RegistrationDeadline = null, EnrollmentMode EnrollmentMode = EnrollmentMode.SelfRegistration,
    string? EligibleFaculty = null, string? EligibleClassName = null, string? CompletionCriteria = null,
    bool CanAssign = false, bool CanCancel = false, DateTimeOffset? CancelledAt = null, string? CancellationReason = null,
    ActivityPhase Phase = ActivityPhase.Draft, DateTimeOffset? SelfCancellationDeadline = null,
    WorkCategory WorkCategory = WorkCategory.CampusCleaning, WeatherCondition? Weather = null, string? WeatherNote = null,
    DateTimeOffset? EndedEarlyAt = null, string? PriorityClassName = null, DateTimeOffset? PriorityUntil = null,
    WorkIntensity WorkIntensity = WorkIntensity.Mixed, GenderEligibility GenderEligibility = GenderEligibility.All,
    double? Latitude = null, double? Longitude = null, int? AllowedRadiusMeters = null);
/// <summary>Class that alone may self-register until the given time (activities created from a class request).</summary>
public sealed record ClassPriorityWindow(string ClassName, DateTimeOffset Until);
/// <summary>Viewer context for per-student eligibility badges on activity lists.</summary>
public sealed record StudentViewerContext(StudentGender? Gender);

public interface IActivityRepository
{
    Task<LaborActivity?> FindActivityAsync(Guid id, bool lockRow, CancellationToken ct);
    Task<Page<ActivityDto>> ListActivitiesAsync(ActivityFilter filter, bool publishedOnly, bool availableOnly,
        DateTimeOffset now, DateTimeOffset? from, DateTimeOffset? to, Guid? eligibleStudentId, CancellationToken ct,
        StudentViewerContext? viewer = null);
    Task AddActivityAsync(LaborActivity activity, CancellationToken ct);
    Task<bool> TryRemoveUnreferencedAsync(LaborActivity activity, CancellationToken ct);
    Task<int> CountRegistrationsAsync(Guid activityId, CancellationToken ct);
    Task<bool> HasRegistrationHistoryAsync(Guid activityId, CancellationToken ct);
    Task<bool> IsEligibleAsync(Guid activityId, Guid studentId, CancellationToken ct);
    Task<int> CountUnresolvedAsync(Guid activityId, CancellationToken ct);
    Task CancelRegistrationsAsync(Guid activityId, DateTimeOffset cancelledAt, CancellationToken ct);
    Task<OpenActivityCounts> CountOpenAsync(DateTimeOffset now, CancellationToken ct);
    Task ApplySessionsToLegacyResultsAsync(Guid activityId, int sessions, CancellationToken ct);
}

/// <summary>
/// Weekly time reserved for registration handling, session counting and certificates (current process:
/// Saturday afternoon). The boundaries are DEMO values from configuration; a null day disables the rule.
/// </summary>
public sealed record LaborSchedulePolicy(DayOfWeek? ReservedDay, TimeOnly ReservedFrom, TimeOnly ReservedTo)
{
    public static readonly LaborSchedulePolicy Default =
        new(LaborCalendar.DefaultReservedDay, LaborCalendar.DefaultReservedFrom, LaborCalendar.DefaultReservedTo);

    public bool Overlaps(DateTimeOffset start, DateTimeOffset end) =>
        ReservedDay is { } day && LaborCalendar.OverlapsReservedTime(start, end, day, ReservedFrom, ReservedTo);

    public string Message => ReservedDay is null ? "" :
        $"{DayName(ReservedDay.Value)} {ReservedFrom:HH:mm}–{ReservedTo:HH:mm} dành cho đăng ký, thống kê buổi và cấp giấy xác nhận; không xếp đợt lao động.";

    private static string DayName(DayOfWeek day) => day switch
    {
        DayOfWeek.Monday => "Thứ Hai", DayOfWeek.Tuesday => "Thứ Ba", DayOfWeek.Wednesday => "Thứ Tư",
        DayOfWeek.Thursday => "Thứ Năm", DayOfWeek.Friday => "Thứ Sáu", DayOfWeek.Saturday => "Thứ Bảy",
        _ => "Chủ nhật"
    };
}

public interface ITransaction
{
    Task<T> RunAsync<T>(Func<CancellationToken, Task<T>> operation, CancellationToken ct);
}

public sealed class ActivityService(IActivityRepository repository, ITransaction transaction, TimeProvider clock,
    LaborSchedulePolicy? schedulePolicy = null, NotificationService? notifications = null,
    IClassRequestActivityReader? classRequests = null, AcademicCatalogService? catalog = null)
{
    private readonly LaborSchedulePolicy schedule = schedulePolicy ?? LaborSchedulePolicy.Default;

    public Task<OpenActivityCounts> CountOpenAsync(CancellationToken ct) => repository.CountOpenAsync(clock.GetUtcNow(), ct);

    public Task<Page<ActivityDto>> ListAsync(ActivityFilter filter, bool publishedOnly, bool availableOnly, CancellationToken ct,
        Guid? eligibleStudentId = null, StudentViewerContext? viewer = null)
    {
        var (from, to) = VietnamTime.Filter(filter.From, filter.To);
        var validation = new InputValidation();
        if (filter.Search?.Length > 200) validation.Add("search", "Tìm kiếm tối đa 200 ký tự.");
        if (filter.Status.HasValue && !Enum.IsDefined(filter.Status.Value)) validation.Add("status", "Trạng thái không hợp lệ.");
        if (filter.Phase.HasValue && !Enum.IsDefined(filter.Phase.Value)) validation.Add("phase", "Giai đoạn không hợp lệ.");
        validation.Check();
        return repository.ListActivitiesAsync(filter with { Search = filter.Search?.Trim() }, publishedOnly,
            availableOnly, clock.GetUtcNow(), from, to, eligibleStudentId, ct, viewer);
    }

    public async Task<ActivityDto> GetAsync(Guid id, bool publishedOnly, CancellationToken ct)
    {
        var activity = await RequireAsync(id, publishedOnly, false, ct);
        return Describe(activity, await repository.CountRegistrationsAsync(id, ct), clock.GetUtcNow());
    }

    public async Task<LaborActivity> RequireAsync(Guid id, bool publishedOnly, bool lockRow, CancellationToken ct)
    {
        var activity = await repository.FindActivityAsync(id, lockRow, ct);
        if (activity is null || (publishedOnly && !activity.IsPublished))
            throw AppException.Missing("ACTIVITY_NOT_FOUND", "Không tìm thấy đợt lao động.");
        return activity;
    }

    public Task<ActivityDto> CreateAsync(Guid adminId, ActivityInput input, CancellationToken ct,
        ClassPriorityWindow? priority = null) =>
        transaction.RunAsync(async token =>
        {
            var now = clock.GetUtcNow();
            var data = Validate(input, now, schedule);
            var eligibleFaculty = data.EligibleFaculty;
            var eligibleClassName = data.EligibleClassName;
            var priorityClassName = priority?.ClassName;
            if (catalog is not null)
            {
                (eligibleFaculty, eligibleClassName, priorityClassName) =
                    await catalog.ValidateActivityAudienceAsync(eligibleFaculty, eligibleClassName, priorityClassName, token);
            }
            var activity = new LaborActivity
            {
                Title = data.Title!,
                Description = data.Description!,
                Location = data.Location!,
                Latitude = data.Latitude,
                Longitude = data.Longitude,
                AllowedRadiusMeters = data.AllowedRadiusMeters,
                StartAt = data.StartAt!.Value,
                EndAt = data.EndAt!.Value,
                RegistrationDeadline = data.RegistrationDeadline,
                EnrollmentMode = data.EnrollmentMode ?? EnrollmentMode.SelfRegistration,
                EligibleFaculty = eligibleFaculty,
                EligibleClassName = eligibleClassName,
                PriorityClassName = priorityClassName,
                PriorityUntil = priority?.Until,
                CompletionCriteria = data.CompletionCriteria,
                WorkCategory = data.WorkCategory ?? WorkCategory.CampusCleaning,
                WorkIntensity = data.WorkIntensity ?? WorkIntensity.Mixed,
                GenderEligibility = data.GenderEligibility ?? GenderEligibility.All,
                Capacity = data.Capacity,
                CreditSessions = data.CreditSessions,
                CreatedBy = adminId,
                CreatedAt = now,
                UpdatedAt = now
            };
            await repository.AddActivityAsync(activity, token);
            return Describe(activity, 0, now);
        }, ct);

    /// <summary>Returns the title, because the audit log can no longer look it up once the draft is gone.</summary>
    public Task<string> DeleteDraftAsync(Guid id, CancellationToken ct) =>
        transaction.RunAsync(async token =>
        {
            // Use the same row lock as publication so only one transition can succeed.
            var activity = await RequireAsync(id, publishedOnly: false, lockRow: true, token);
            if (activity.Status != ActivityStatus.Draft)
                throw new AppException("ACTIVITY_NOT_DRAFT", "Chỉ có thể xóa đợt lao động còn ở trạng thái nháp.");
            if (!await repository.TryRemoveUnreferencedAsync(activity, token))
                throw new AppException("ACTIVITY_IN_USE", "Đợt nháp đã có dữ liệu liên quan nên không thể xóa.");
            return activity.Title;
        }, ct);

    public Task<ActivityDto> UpdateAsync(Guid id, ActivityInput input, CancellationToken ct) =>
        transaction.RunAsync(async token =>
        {
            var activity = await RequireAsync(id, false, true, token);
            var now = clock.GetUtcNow();
            if (activity.Status is ActivityStatus.Completed or ActivityStatus.Cancelled)
                throw new AppException("ACTIVITY_LOCKED", "Đợt đã hoàn tất hoặc đã hủy.");
            var legacyHours = activity.CreditSessions is null ? activity.CreditHours : null;
            if (legacyHours is not null && input.CreditSessions is > 0)
                throw new AppException("ACTIVITY_LEGACY_CREDIT_REQUIRED", "Hãy cài số buổi ở trang chi tiết đợt cũ.");
            var data = Validate(input, now, schedule, legacyHours, activity.RegistrationDeadline, activity.StartAt, activity.EndAt);
            // Spec MO_RONG 3.2: once the activity has started only descriptive fields may change.
            if (activity.IsPublished && now >= activity.StartAt && (data.StartAt != activity.StartAt ||
                    data.EndAt != activity.EndAt || data.CreditSessions != activity.CreditSessions ||
                    data.Capacity != activity.Capacity || data.RegistrationDeadline != activity.RegistrationDeadline ||
                    (data.EnrollmentMode ?? activity.EnrollmentMode) != activity.EnrollmentMode ||
                    data.EligibleFaculty != activity.EligibleFaculty || data.EligibleClassName != activity.EligibleClassName ||
                    data.CompletionCriteria != activity.CompletionCriteria ||
                    (data.WorkCategory ?? activity.WorkCategory) != activity.WorkCategory ||
                    (data.WorkIntensity ?? activity.WorkIntensity) != activity.WorkIntensity ||
                    (data.GenderEligibility ?? activity.GenderEligibility) != activity.GenderEligibility ||
                    data.Latitude != activity.Latitude || data.Longitude != activity.Longitude ||
                    data.AllowedRadiusMeters != activity.AllowedRadiusMeters))
                throw new AppException("ACTIVITY_LOCKED", "Đợt đã bắt đầu: chỉ sửa được tên, mô tả và địa điểm.");
            var count = await repository.CountRegistrationsAsync(id, token);
            var hasRegistrations = await repository.HasRegistrationHistoryAsync(id, token);
            if ((data.GenderEligibility ?? activity.GenderEligibility) != activity.GenderEligibility && hasRegistrations)
                throw new AppException("ACTIVITY_GENDER_LOCKED", "Đợt đã có người đăng ký nên không thể thay đổi điều kiện giới tính.");
            if ((activity.StartAt != data.StartAt || activity.EndAt != data.EndAt || activity.CreditSessions != data.CreditSessions ||
                 activity.CompletionCriteria != data.CompletionCriteria) &&
                hasRegistrations)
                throw new AppException("ACTIVITY_SCHEDULE_LOCKED", "Đợt đã có đăng ký. Lịch, tiêu chí và mức công nhận được giữ cố định.");
            if (data.Capacity < count)
                throw new AppException("CAPACITY_TOO_LOW", $"Sức chứa phải từ {count} chỗ trở lên.");

            var eligibleFaculty = data.EligibleFaculty;
            var eligibleClassName = data.EligibleClassName;
            if (catalog is not null && (!activity.IsPublished || now < activity.StartAt))
            {
                var facUnchanged = string.Equals(activity.EligibleFaculty, eligibleFaculty, StringComparison.OrdinalIgnoreCase);
                var clsUnchanged = string.Equals(activity.EligibleClassName, eligibleClassName, StringComparison.OrdinalIgnoreCase);
                if (facUnchanged && clsUnchanged)
                {
                    eligibleFaculty = activity.EligibleFaculty;
                    eligibleClassName = activity.EligibleClassName;
                }
                else
                {
                    (eligibleFaculty, eligibleClassName, _) =
                        await catalog.ValidateActivityAudienceAsync(eligibleFaculty, eligibleClassName, null, token);
                }
            }

            activity.Title = data.Title!;
            activity.Description = data.Description!;
            activity.Location = data.Location!;
            activity.Latitude = data.Latitude;
            activity.Longitude = data.Longitude;
            activity.AllowedRadiusMeters = data.AllowedRadiusMeters;
            activity.StartAt = data.StartAt!.Value;
            activity.EndAt = data.EndAt!.Value;
            activity.RegistrationDeadline = data.RegistrationDeadline;
            activity.EnrollmentMode = data.EnrollmentMode ?? activity.EnrollmentMode;
            activity.EligibleFaculty = eligibleFaculty;
            activity.EligibleClassName = eligibleClassName;
            activity.CompletionCriteria = data.CompletionCriteria;
            activity.WorkCategory = data.WorkCategory ?? activity.WorkCategory;
            activity.WorkIntensity = data.WorkIntensity ?? activity.WorkIntensity;
            activity.GenderEligibility = data.GenderEligibility ?? activity.GenderEligibility;
            activity.Capacity = data.Capacity;
            activity.CreditSessions = data.CreditSessions;
            activity.UpdatedAt = now;
            return Describe(activity, count, now);
        }, ct);

    public Task<ActivityDto> ConfigureLegacySessionsAsync(Guid id, LegacySessionCreditInput input, CancellationToken ct) =>
        transaction.RunAsync(async token =>
        {
            var activity = await RequireAsync(id, false, true, token);
            var sessions = input.CreditSessions;
            if (sessions is not > 0) throw InvalidSessionCredit();
            if (activity.CreditHours is null)
                throw new AppException("ACTIVITY_NOT_LEGACY", "Thao tác này dành cho đợt đã lưu theo giờ.");
            if (activity.CreditSessions is int configured && configured != sessions.Value)
                throw new AppException("ACTIVITY_LEGACY_CREDIT_LOCKED", "Đợt cũ đã được cài số buổi công nhận.");

            var now = clock.GetUtcNow();
            if (activity.CreditSessions is null)
            {
                activity.CreditSessions = sessions.Value;
                activity.UpdatedAt = now;
            }
            await repository.ApplySessionsToLegacyResultsAsync(id, sessions.Value, token);
            return Describe(activity, await repository.CountRegistrationsAsync(id, token), now);
        }, ct);

    public Task<ActivityDto> TransitionAsync(Guid id, ActivityStatus target, CancellationToken ct) =>
        transaction.RunAsync(async token =>
        {
            var activity = await RequireAsync(id, false, true, token);
            var now = clock.GetUtcNow();
            switch (target)
            {
                case ActivityStatus.Open when activity.Status is ActivityStatus.Draft or ActivityStatus.Closed:
                    if (now >= activity.StartAt) throw RegistrationRules.Started();
                    if (activity.EnrollmentMode == EnrollmentMode.SelfRegistration && now >= activity.RegistrationDeadline)
                        throw RegistrationRules.Error("REGISTRATION_DEADLINE_PASSED");
                    break;
                case ActivityStatus.Closed when activity.Status == ActivityStatus.Open:
                    break;
                // An ended activity can be finalized straight from Open; registration is impossible after the start.
                case ActivityStatus.Completed when activity.Status is ActivityStatus.Open or ActivityStatus.Closed:
                    if (!activity.HasEndedAt(now)) throw RegistrationRules.NotEnded();
                    var unresolved = await repository.CountUnresolvedAsync(id, token);
                    if (unresolved > 0)
                        throw new AppException("UNRESOLVED_REGISTRATIONS", $"Còn {unresolved} đăng ký cần xử lý.");
                    break;
                default:
                    throw new AppException("INVALID_ACTIVITY_TRANSITION", "Không thể chuyển sang trạng thái này.");
            }
            activity.Status = target;
            activity.UpdatedAt = now;
            if (notifications is not null && target == ActivityStatus.Closed && activity.PhaseAt(now) == ActivityPhase.AwaitingResults)
            {
                await notifications.NotifyAdminsAsync(
                    NotificationType.ActivityAwaitingResults,
                    "Đợt chờ xử lý kết quả",
                    $"Đợt \"{activity.Title}\" đã kết thúc và đang chờ xử lý kết quả.",
                    "activity",
                    activity.Id,
                    token);
            }
            return Describe(activity, await repository.CountRegistrationsAsync(id, token), now);
        }, ct);

    public Task<ActivityDto> CancelAsync(Guid adminId, Guid id, CancelActivityInput input, CancellationToken ct)
    {
        var validation = new InputValidation();
        var reason = validation.Required(input.Reason, 1000, "reason");
        validation.Check();

        return transaction.RunAsync(async token =>
        {
            var activity = await RequireAsync(id, false, true, token);
            var now = clock.GetUtcNow();
            if (activity.Status == ActivityStatus.Cancelled)
            {
                if (activity.CancellationReason != reason)
                    throw new AppException("ACTIVITY_CANCELLED", "Đợt đã bị hủy và lý do đã được lưu.");
                return Describe(activity, 0, now);
            }
            if (activity.Status is not (ActivityStatus.Open or ActivityStatus.Closed))
                throw new AppException("INVALID_ACTIVITY_TRANSITION", "Chỉ hủy được đợt đã công bố và chưa hoàn tất.");
            if (now >= activity.StartAt) throw RegistrationRules.Started();

            var participantUserIds = notifications is null
                ? []
                : await notifications.ListActivityParticipantUserIdsAsync(activity.Id, token);
            // The class representative hears about the cancellation even when not taking part.
            if (notifications is not null && classRequests is not null &&
                await classRequests.FindByActivityAsync(activity.Id, token) is { } owner)
                participantUserIds = [.. participantUserIds, owner.RepresentativeUserId];

            activity.Status = ActivityStatus.Cancelled;
            activity.CancelledAt = now;
            activity.CancelledBy = adminId;
            activity.CancellationReason = reason;
            activity.UpdatedAt = now;
            await repository.CancelRegistrationsAsync(activity.Id, now, token);
            if (notifications is not null && participantUserIds.Count > 0)
            {
                await notifications.NotifyUsersAsync(
                    participantUserIds,
                    NotificationType.ActivityCancelled,
                    "Đợt lao động đã bị hủy",
                    $"Đợt \"{activity.Title}\" đã bị hủy. Lý do: {reason}",
                    "activity",
                    activity.Id,
                    token);
            }
            return Describe(activity, 0, now);
        }, ct);
    }

    public static ActivityDto Describe(LaborActivity activity, int count, DateTimeOffset now,
        StudentViewerContext? viewer = null)
    {
        var reason = RegistrationRules.ActivityBlock(activity.Status, activity.StartAt, activity.Capacity, count, now,
            activity.RegistrationDeadline, activity.EnrollmentMode);
        if (reason is null && viewer is not null)
            reason = RegistrationRules.GenderBlock(activity.GenderEligibility, viewer.Gender);
        return new(activity.Id, activity.Title, activity.Description, activity.Location, activity.StartAt, activity.EndAt,
            activity.CreditHours, activity.Capacity, count, Math.Max(0, activity.Capacity - count), activity.Status,
            reason is null, reason, now, activity.CreditSessions, activity.RegistrationDeadline, activity.EnrollmentMode,
            activity.EligibleFaculty, activity.EligibleClassName, activity.CompletionCriteria,
            RegistrationRules.AssignmentBlock(activity, now) is null,
            (activity.Status is ActivityStatus.Open or ActivityStatus.Closed) && now < activity.StartAt,
            activity.CancelledAt, activity.CancellationReason, activity.PhaseAt(now), activity.SelfCancellationDeadline,
            activity.WorkCategory, activity.Weather, activity.WeatherNote, activity.EndedEarlyAt,
            activity.PriorityUntil > now ? activity.PriorityClassName : null,
            activity.PriorityUntil > now ? activity.PriorityUntil : null,
            activity.WorkIntensity, activity.GenderEligibility,
            activity.Latitude, activity.Longitude, activity.AllowedRadiusMeters);
    }

    private static ActivityInput Validate(ActivityInput input, DateTimeOffset now, LaborSchedulePolicy schedule,
        decimal? legacyHours = null,
        DateTimeOffset? currentDeadline = null, DateTimeOffset? currentStart = null, DateTimeOffset? currentEnd = null)
    {
        var validation = new InputValidation();
        var title = validation.Required(input.Title, 200, "title");
        var description = validation.Required(input.Description, 4000, "description");
        var location = validation.Required(input.Location, 300, "location");
        var faculty = input.EligibleFaculty?.Trim();
        var className = input.EligibleClassName?.Trim();
        var criteria = input.CompletionCriteria?.Trim();
        if (faculty?.Length > 120) validation.Add("eligibleFaculty", "Tên khoa tối đa 120 ký tự.");
        if (className?.Length > 100) validation.Add("eligibleClassName", "Tên lớp tối đa 100 ký tự.");
        if (criteria?.Length > 4000) validation.Add("completionCriteria", "Tiêu chí tối đa 4.000 ký tự.");
        if (input.EnrollmentMode is { } mode && !Enum.IsDefined(mode))
            validation.Add("enrollmentMode", "Chọn cách nhận danh sách hợp lệ.");
        if (input.WorkCategory is { } category && !Enum.IsDefined(category))
            validation.Add("workCategory", "Chọn loại công việc hợp lệ.");
        if (input.WorkIntensity is { } intensity && !Enum.IsDefined(intensity))
            validation.Add("workIntensity", "Chọn mức độ công việc hợp lệ.");
        if (input.GenderEligibility is { } gender && !Enum.IsDefined(gender))
            validation.Add("genderEligibility", "Chọn đối tượng tham gia hợp lệ.");
        if (input.StartAt is null || (input.StartAt <= now && input.StartAt != currentStart) || input.StartAt.Value.Year > 2099)
            validation.Add("startAt", "Chọn thời điểm bắt đầu trong tương lai, tối đa đến năm 2099.");
        if (input.EndAt is null || input.EndAt <= input.StartAt || input.EndAt.Value.Year > 2099)
            validation.Add("endAt", "Thời điểm kết thúc phải sau thời điểm bắt đầu.");
        // Only a new or changed schedule is checked, so activities created before this rule stay editable.
        else if (input.StartAt is not null && (input.StartAt != currentStart || input.EndAt != currentEnd) &&
                 schedule.Overlaps(input.StartAt!.Value, input.EndAt.Value))
            validation.Add("startAt", schedule.Message);
        if (input.RegistrationDeadline > input.StartAt || input.RegistrationDeadline is { Year: < 2000 or > 2099 })
            validation.Add("registrationDeadline", "Hạn đăng ký phải chậm nhất là giờ bắt đầu đợt.");
        else if (input.RegistrationDeadline is { } deadline && deadline != currentDeadline && deadline <= now)
            validation.Add("registrationDeadline", "Hạn đăng ký mới phải ở tương lai.");
        if (input.Capacity <= 0) validation.Add("capacity", "Sức chứa phải là số nguyên dương.");
        if (input.CreditSessions is <= 0 || input.CreditSessions is null && legacyHours is null)
            validation.Add("creditSessions", "Nhập số buổi công nhận là số nguyên dương.");
        if (input.CreditSessions is null && legacyHours is not null && input.StartAt < input.EndAt &&
            legacyHours > (decimal)(input.EndAt!.Value - input.StartAt!.Value).Ticks / TimeSpan.TicksPerHour)
            validation.Add("endAt", "Thời lượng phải đủ cho số giờ công nhận đã lưu của đợt cũ.");

        int? resolvedRadius = input.AllowedRadiusMeters;
        var hasLat = input.Latitude.HasValue;
        var hasLng = input.Longitude.HasValue;
        if (hasLat != hasLng)
        {
            validation.Add(hasLat ? "longitude" : "latitude", "Nhập đầy đủ cả vĩ độ và kinh độ, hoặc để trống cả hai.");
        }
        else if (hasLat && hasLng)
        {
            var lat = input.Latitude!.Value;
            var lng = input.Longitude!.Value;
            if (!double.IsFinite(lat) || lat is < -90 or > 90)
                validation.Add("latitude", "Vĩ độ phải nằm trong khoảng -90 đến 90.");
            if (!double.IsFinite(lng) || lng is < -180 or > 180)
                validation.Add("longitude", "Kinh độ phải nằm trong khoảng -180 đến 180.");
            resolvedRadius ??= 200;
            if (resolvedRadius is < 20 or > 5000)
                validation.Add("allowedRadiusMeters", "Bán kính cho phép phải từ 20 đến 5.000 mét.");
        }
        else if (input.AllowedRadiusMeters.HasValue)
        {
            validation.Add("allowedRadiusMeters", "Cần nhập tọa độ trước khi cấu hình bán kính cho phép.");
        }

        validation.Check();
        return input with
        {
            Title = title,
            Description = description,
            Location = location,
            StartAt = input.StartAt!.Value.ToUniversalTime(),
            EndAt = input.EndAt!.Value.ToUniversalTime(),
            RegistrationDeadline = input.RegistrationDeadline?.ToUniversalTime(),
            EligibleFaculty = string.IsNullOrEmpty(faculty) ? null : faculty,
            EligibleClassName = string.IsNullOrEmpty(className) ? null : className,
            CompletionCriteria = string.IsNullOrEmpty(criteria) ? null : criteria,
            AllowedRadiusMeters = hasLat && hasLng ? resolvedRadius : null
        };
    }

    private static AppException InvalidSessionCredit() =>
        AppException.Invalid(new() { ["creditSessions"] = ["Nhập số buổi công nhận là số nguyên dương."] });
}
