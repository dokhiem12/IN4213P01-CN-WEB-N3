using StudentLabor.Application.Features.Registrations;
using StudentLabor.Domain;

namespace StudentLabor.Application.Features.Activities;

public sealed record ActivityInput(string? Title, string? Description, string? Location, DateTimeOffset? StartAt,
    DateTimeOffset? EndAt, int? CreditSessions, int Capacity);
public sealed record ActivityFilter(string? Search = null, ActivityStatus? Status = null,
    DateOnly? From = null, DateOnly? To = null, int Page = 1);
public sealed record LegacySessionCreditInput(int? CreditSessions);
public sealed record OpenActivityCounts(int Open, int Available);
public sealed record ActivityDto(Guid Id, string Title, string Description, string Location, DateTimeOffset StartAt,
    DateTimeOffset EndAt, decimal? CreditHours, int Capacity, int RegisteredCount, int RemainingSlots,
    ActivityStatus Status, bool CanRegisterByActivityState, string? RegistrationBlockCode, DateTimeOffset ObservedAt,
    int? CreditSessions);

public interface IActivityRepository
{
    Task<LaborActivity?> FindActivityAsync(Guid id, bool lockRow, CancellationToken ct);
    Task<Page<ActivityDto>> ListActivitiesAsync(ActivityFilter filter, bool publishedOnly, bool availableOnly,
        DateTimeOffset now, DateTimeOffset? from, DateTimeOffset? to, CancellationToken ct);
    Task AddActivityAsync(LaborActivity activity, CancellationToken ct);
    Task<int> CountRegistrationsAsync(Guid activityId, CancellationToken ct);
    Task<int> CountUnresolvedAsync(Guid activityId, CancellationToken ct);
    Task<OpenActivityCounts> CountOpenAsync(DateTimeOffset now, CancellationToken ct);
    Task ApplySessionsToLegacyResultsAsync(Guid activityId, int sessions, CancellationToken ct);
}

public interface ITransaction
{
    Task<T> RunAsync<T>(Func<CancellationToken, Task<T>> operation, CancellationToken ct);
}

public sealed class ActivityService(IActivityRepository repository, ITransaction transaction, TimeProvider clock)
{
    public Task<OpenActivityCounts> CountOpenAsync(CancellationToken ct) => repository.CountOpenAsync(clock.GetUtcNow(), ct);

    public Task<Page<ActivityDto>> ListAsync(ActivityFilter filter, bool publishedOnly, bool availableOnly, CancellationToken ct)
    {
        var (from, to) = VietnamTime.Filter(filter.From, filter.To);
        var validation = new InputValidation();
        if (filter.Search?.Length > 200) validation.Add("search", "Tìm kiếm tối đa 200 ký tự.");
        if (filter.Status.HasValue && !Enum.IsDefined(filter.Status.Value)) validation.Add("status", "Trạng thái không hợp lệ.");
        validation.Check();
        return repository.ListActivitiesAsync(filter with { Search = filter.Search?.Trim() }, publishedOnly,
            availableOnly, clock.GetUtcNow(), from, to, ct);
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

    public Task<ActivityDto> CreateAsync(Guid adminId, ActivityInput input, CancellationToken ct) =>
        transaction.RunAsync(async token =>
        {
            var now = clock.GetUtcNow();
            var data = Validate(input, now);
            var activity = new LaborActivity
            {
                Title = data.Title!,
                Description = data.Description!,
                Location = data.Location!,
                StartAt = data.StartAt!.Value,
                EndAt = data.EndAt!.Value,
                Capacity = data.Capacity,
                CreditSessions = data.CreditSessions,
                CreatedBy = adminId,
                CreatedAt = now,
                UpdatedAt = now
            };
            await repository.AddActivityAsync(activity, token);
            return Describe(activity, 0, now);
        }, ct);

    public Task<ActivityDto> UpdateAsync(Guid id, ActivityInput input, CancellationToken ct) =>
        transaction.RunAsync(async token =>
        {
            var activity = await RequireAsync(id, false, true, token);
            var now = clock.GetUtcNow();
            if (activity.Status == ActivityStatus.Completed || now >= activity.StartAt && activity.IsPublished)
                throw new AppException("ACTIVITY_LOCKED", "Đợt đã bắt đầu hoặc đã hoàn tất.");
            var legacyHours = activity.CreditSessions is null ? activity.CreditHours : null;
            if (legacyHours is not null && input.CreditSessions is > 0)
                throw new AppException("ACTIVITY_LEGACY_CREDIT_REQUIRED", "Hãy cài số buổi ở trang chi tiết đợt cũ.");
            var data = Validate(input, now, legacyHours);
            var count = await repository.CountRegistrationsAsync(id, token);
            if (count > 0 && (activity.StartAt != data.StartAt || activity.EndAt != data.EndAt || activity.CreditSessions != data.CreditSessions))
                throw new AppException("ACTIVITY_SCHEDULE_LOCKED", "Đợt đã có đăng ký. Lịch và mức công nhận được giữ cố định.");
            if (data.Capacity < count)
                throw new AppException("CAPACITY_TOO_LOW", $"Sức chứa phải từ {count} chỗ trở lên.");

            activity.Title = data.Title!;
            activity.Description = data.Description!;
            activity.Location = data.Location!;
            activity.StartAt = data.StartAt!.Value;
            activity.EndAt = data.EndAt!.Value;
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
                    break;
                case ActivityStatus.Closed when activity.Status == ActivityStatus.Open:
                    break;
                case ActivityStatus.Completed when activity.Status == ActivityStatus.Closed:
                    if (now < activity.EndAt) throw RegistrationRules.NotEnded();
                    var unresolved = await repository.CountUnresolvedAsync(id, token);
                    if (unresolved > 0)
                        throw new AppException("UNRESOLVED_REGISTRATIONS", $"Còn {unresolved} đăng ký cần xử lý.");
                    break;
                default:
                    throw new AppException("INVALID_ACTIVITY_TRANSITION", "Không thể chuyển sang trạng thái này.");
            }
            activity.Status = target;
            activity.UpdatedAt = now;
            return Describe(activity, await repository.CountRegistrationsAsync(id, token), now);
        }, ct);

    public static ActivityDto Describe(LaborActivity activity, int count, DateTimeOffset now)
    {
        var reason = RegistrationRules.ActivityBlock(activity.Status, activity.StartAt, activity.Capacity, count, now);
        return new(activity.Id, activity.Title, activity.Description, activity.Location, activity.StartAt, activity.EndAt,
            activity.CreditHours, activity.Capacity, count, Math.Max(0, activity.Capacity - count), activity.Status,
            reason is null, reason, now, activity.CreditSessions);
    }

    private static ActivityInput Validate(ActivityInput input, DateTimeOffset now, decimal? legacyHours = null)
    {
        var validation = new InputValidation();
        var title = validation.Required(input.Title, 200, "title");
        var description = validation.Required(input.Description, 4000, "description");
        var location = validation.Required(input.Location, 300, "location");
        if (input.StartAt is null || input.StartAt <= now || input.StartAt.Value.Year > 2099)
            validation.Add("startAt", "Chọn thời điểm bắt đầu trong tương lai, tối đa đến năm 2099.");
        if (input.EndAt is null || input.EndAt <= input.StartAt || input.EndAt.Value.Year > 2099)
            validation.Add("endAt", "Thời điểm kết thúc phải sau thời điểm bắt đầu.");
        if (input.Capacity <= 0) validation.Add("capacity", "Sức chứa phải là số nguyên dương.");
        if (input.CreditSessions is <= 0 || input.CreditSessions is null && legacyHours is null)
            validation.Add("creditSessions", "Nhập số buổi công nhận là số nguyên dương.");
        if (input.CreditSessions is null && legacyHours is not null && input.StartAt < input.EndAt &&
            legacyHours > (decimal)(input.EndAt!.Value - input.StartAt!.Value).Ticks / TimeSpan.TicksPerHour)
            validation.Add("endAt", "Thời lượng phải đủ cho số giờ công nhận đã lưu của đợt cũ.");
        validation.Check();
        return input with
        {
            Title = title,
            Description = description,
            Location = location,
            StartAt = input.StartAt!.Value.ToUniversalTime(),
            EndAt = input.EndAt!.Value.ToUniversalTime()
        };
    }

    private static AppException InvalidSessionCredit() =>
        AppException.Invalid(new() { ["creditSessions"] = ["Nhập số buổi công nhận là số nguyên dương."] });
}
