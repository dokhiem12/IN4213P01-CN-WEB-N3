using StudentLabor.Application.Features.Activities;
using StudentLabor.Application.Features.Identity;
using StudentLabor.Domain;

namespace StudentLabor.Application.Features.Registrations;

public sealed record ActivitySnapshot(Guid Id, string Title, string Location, DateTimeOffset StartAt,
    DateTimeOffset EndAt, int? CreditSessions)
{
    public static ActivitySnapshot From(LaborActivity activity) =>
        new(activity.Id, activity.Title, activity.Location, activity.StartAt, activity.EndAt, activity.CreditSessions);

    public static ActivitySnapshot From(ActivityDto activity) =>
        new(activity.Id, activity.Title, activity.Location, activity.StartAt, activity.EndAt, activity.CreditSessions);
}

public sealed record RegistrationDto(Guid Id, Guid ActivityId, RegistrationStatus Status, int RemainingSlots);
public sealed record HistoryItem
{
    public Guid Id { get; init; }
    public Guid ActivityId { get; init; }
    public required string Title { get; init; }
    public required string Location { get; init; }
    public DateTimeOffset StartAt { get; init; }
    public DateTimeOffset EndAt { get; init; }
    public DateTimeOffset RegisteredAt { get; init; }
    public RegistrationStatus Status { get; init; }
    public AttendanceStatus? Attendance { get; init; }
    public decimal? RecognizedHours { get; init; }
    public int? RecognizedSessions { get; init; }
}
public sealed record ActivityRegistration(Guid Id, string StudentCode, string FullName, string ClassName,
    DateTimeOffset RegisteredAt, RegistrationStatus Status, AttendanceStatus? Attendance, decimal? RecognizedHours,
    int? RecognizedSessions);
public sealed record StudentDashboard(decimal TotalRecognizedHours, int CompletedCount, int RegistrationCount,
    int UpcomingCount, IReadOnlyList<HistoryItem> Upcoming, long TotalRecognizedSessions);
public sealed record AdminDashboard(int StudentCount, int ActivityCount, int RegistrationCount, int CompletedCount,
    IReadOnlyList<ActivityDto> RecentActivities);
public sealed record ResultsDto(decimal TotalRecognizedHours, int CompletedCount, Page<HistoryItem> Results,
    long TotalRecognizedSessions);
public sealed record LaborProgressPolicy(int? DemoRequiredSessions);
public sealed record LaborProgress(long TotalRecognizedSessions, int CompletedCount,
    int? RequiredSessions, long? RemainingSessions, bool IsDemo);

public interface IRegistrationRepository
{
    Task<bool> LockStudentAsync(Guid studentId, CancellationToken ct);
    Task<bool> AlreadyRegisteredAsync(Guid activityId, Guid studentId, CancellationToken ct);
    Task<bool> ScheduleConflictAsync(Guid studentId, DateTimeOffset start, DateTimeOffset end,
        DateTimeOffset now, CancellationToken ct);
    Task AddRegistrationAsync(LaborRegistration registration, CancellationToken ct);
    Task<Page<HistoryItem>> HistoryAsync(Guid studentId, RegistrationStatus? status, int page,
        DateTimeOffset? from, DateTimeOffset? to, CancellationToken ct);
    Task<Page<ActivityRegistration>> ActivityRegistrationsAsync(Guid activityId, int page, CancellationToken ct);
    Task<LaborRegistration?> FindRegistrationAsync(Guid activityId, Guid id, CancellationToken ct);
    Task<Attendance?> FindAttendanceAsync(Guid registrationId, CancellationToken ct);
    Task<LaborResult?> FindResultAsync(Guid registrationId, CancellationToken ct);
    Task AddAttendanceAsync(Attendance attendance, CancellationToken ct);
    Task AddResultAsync(LaborResult result, CancellationToken ct);
    Task<StudentDashboard> StudentDashboardAsync(Guid studentId, DateTimeOffset now, CancellationToken ct);
    Task<AdminDashboard> AdminDashboardAsync(DateTimeOffset now, CancellationToken ct);
}

public static class RegistrationRules
{
    public static string? ActivityBlock(ActivityStatus status, DateTimeOffset start, int capacity,
        int count, DateTimeOffset now)
    {
        if (status != ActivityStatus.Open) return "REGISTRATION_CLOSED";
        if (now >= start) return "ACTIVITY_STARTED";
        return count >= capacity ? "ACTIVITY_FULL" : null;
    }

    public static AppException Error(string code) => code switch
    {
        "ACTIVITY_STARTED" => Started(),
        "REGISTRATION_CLOSED" => new(code, "Đợt hiện không nhận đăng ký."),
        "ALREADY_REGISTERED" => new(code, "Bạn đã đăng ký đợt này."),
        "ACTIVITY_FULL" => new(code, "Đợt lao động đã hết chỗ."),
        "SCHEDULE_CONFLICT" => new(code, "Đợt này trùng lịch với một đợt bạn đã đăng ký."),
        _ => throw new ArgumentOutOfRangeException(nameof(code))
    };

    public static AppException Started() => new("ACTIVITY_STARTED", "Đợt lao động đã bắt đầu.");
    public static AppException NotEnded() => new("ACTIVITY_NOT_ENDED", "Đợt lao động chưa kết thúc.");
}

public sealed class RegistrationService(ActivityService activities, IActivityRepository activityRepository,
    IRegistrationRepository repository, ILaborResultsReader results, IdentityService identity,
    ITransaction transaction, TimeProvider clock, LaborProgressPolicy progressPolicy)
{
    public async Task<ActivityDto> GetDetailsAsync(Guid userId, Guid activityId, CancellationToken ct)
    {
        var student = await identity.RequireStudentAsync(userId, ct);
        var activity = await activities.RequireAsync(activityId, true, false, ct);
        var count = await activityRepository.CountRegistrationsAsync(activityId, ct);
        var now = clock.GetUtcNow();
        var reason = await GetBlockAsync(activity, student.Id, count, now, ct);
        return ActivityService.Describe(activity, count, now) with { RegistrationBlockCode = reason };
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
            var reason = await GetBlockAsync(activity, student.Id, count, now, token);
            if (reason is not null) throw RegistrationRules.Error(reason);
            var registration = new LaborRegistration
            {
                ActivityId = activityId,
                StudentId = student.Id,
                RegisteredAt = now
            };
            await repository.AddRegistrationAsync(registration, token);
            return new RegistrationDto(registration.Id, activityId, registration.Status, activity.Capacity - count - 1);
        }, ct);

    public async Task<Page<HistoryItem>> MyHistoryAsync(Guid userId, RegistrationStatus? status, int page,
        DateOnly? from, DateOnly? to, CancellationToken ct)
    {
        if (status.HasValue && !Enum.IsDefined(status.Value))
            throw AppException.Invalid(new() { ["status"] = ["Trạng thái không hợp lệ."] });
        var (start, end) = VietnamTime.Filter(from, to);
        var student = await identity.RequireStudentAsync(userId, ct);
        return await repository.HistoryAsync(student.Id, status, page, start, end, ct);
    }

    public async Task<Page<ActivityRegistration>> ForActivityAsync(Guid activityId, int page, CancellationToken ct)
    {
        await activities.RequireAsync(activityId, false, false, ct);
        return await repository.ActivityRegistrationsAsync(activityId, page, ct);
    }

    public async Task<LaborTotals> MyTotalsAsync(Guid userId, CancellationToken ct) =>
        await results.GetTotalsAsync((await identity.RequireStudentAsync(userId, ct)).Id, ct);

    public async Task<LaborProgress> MyProgressAsync(Guid userId, CancellationToken ct)
    {
        var totals = await MyTotalsAsync(userId, ct);
        var required = progressPolicy.DemoRequiredSessions;
        return new(totals.TotalRecognizedSessions, totals.CompletedCount, required,
            required is int target ? Math.Max(0L, target - totals.TotalRecognizedSessions) : null,
            required.HasValue);
    }

    public async Task<ResultsDto> MyResultsAsync(Guid userId, int page, CancellationToken ct)
    {
        var totals = await MyTotalsAsync(userId, ct);
        var history = await MyHistoryAsync(userId, RegistrationStatus.Completed, page, null, null, ct);
        return new(totals.TotalRecognizedHours, totals.CompletedCount, history, totals.TotalRecognizedSessions);
    }

    public async Task<StudentDashboard> StudentDashboardAsync(Guid userId, CancellationToken ct) =>
        await repository.StudentDashboardAsync((await identity.RequireStudentAsync(userId, ct)).Id, clock.GetUtcNow(), ct);

    public Task<AdminDashboard> AdminDashboardAsync(CancellationToken ct) =>
        repository.AdminDashboardAsync(clock.GetUtcNow(), ct);

    private async Task<string?> GetBlockAsync(LaborActivity activity, Guid studentId, int count,
        DateTimeOffset now, CancellationToken ct)
    {
        var reason = RegistrationRules.ActivityBlock(activity.Status, activity.StartAt, activity.Capacity, count, now);
        if (reason is "REGISTRATION_CLOSED" or "ACTIVITY_STARTED") return reason;
        if (await repository.AlreadyRegisteredAsync(activity.Id, studentId, ct)) return "ALREADY_REGISTERED";
        if (reason is not null) return reason;
        return await repository.ScheduleConflictAsync(studentId, activity.StartAt, activity.EndAt, now, ct)
            ? "SCHEDULE_CONFLICT" : null;
    }
}
