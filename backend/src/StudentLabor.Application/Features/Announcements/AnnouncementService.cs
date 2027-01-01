using StudentLabor.Application.Features.Activities;
using StudentLabor.Application.Features.Notifications;
using StudentLabor.Application.Features.Registrations;
using StudentLabor.Domain;

namespace StudentLabor.Application.Features.Announcements;

/// <summary>DEMO limits that keep the notification bell useful: a few messages per activity, spaced apart.</summary>
public sealed record AnnouncementPolicy(int MaxPerActivity = 3, int MinHoursBetween = 6);

public sealed record AnnouncementInput(AnnouncementKind? Kind, string? Faculty = null, string? ClassName = null,
    bool OnlyMissingSessions = false, string? Note = null);

public sealed record AnnouncementDto(Guid Id, AnnouncementKind Kind, string? Faculty, string? ClassName,
    bool OnlyMissingSessions, string? Note, int RecipientCount, string SentByName, DateTimeOffset SentAt);

public sealed record AnnouncementPreview(int RecipientCount, string Title, string Message);

/// <param name="InvitationBlock">Why students cannot register now, or null when an invitation makes sense.</param>
/// <param name="NextAllowedAt">Set while the minimum gap since the last announcement has not passed.</param>
public sealed record AnnouncementOverview(int Remaining, int MaxPerActivity, int MinHoursBetween,
    DateTimeOffset? NextAllowedAt, string? InvitationBlock, bool CanFilterMissingSessions,
    IReadOnlyList<AnnouncementDto> Items);

/// <param name="RequiredSessions">Standard requirement when only students below their target are wanted; otherwise null.</param>
public sealed record InvitationAudience(string? Faculty, string? ClassName, int? RequiredSessions);

public interface IAnnouncementRepository
{
    /// <summary>Students who could register right now: the same conditions as self-registration, locked accounts excluded.</summary>
    Task<IReadOnlyList<Guid>> FindInviteesAsync(LaborActivity activity, InvitationAudience audience,
        DateTimeOffset now, CancellationToken ct);
    Task<IReadOnlyList<Guid>> FindParticipantsAsync(Guid activityId, CancellationToken ct);
    Task<IReadOnlyList<AnnouncementDto>> ListAsync(Guid activityId, CancellationToken ct);
    Task AddAsync(ActivityAnnouncement announcement, CancellationToken ct);
}

public sealed class AnnouncementService(IAnnouncementRepository repository, ActivityService activities,
    IActivityRepository activityRepository, NotificationService notifications, LaborProgressPolicy progress,
    AnnouncementPolicy policy, ITransaction transaction, TimeProvider clock)
{
    private const int MaxNoteLength = 300;

    public async Task<AnnouncementOverview> OverviewAsync(Guid activityId, CancellationToken ct)
    {
        var activity = await activities.RequireAsync(activityId, false, false, ct);
        var now = clock.GetUtcNow();
        var items = await repository.ListAsync(activityId, ct);
        var registered = await activityRepository.CountRegistrationsAsync(activityId, ct);
        var block = InvitationBlock(activity, registered, now);
        return new(Math.Max(0, policy.MaxPerActivity - items.Count), policy.MaxPerActivity, policy.MinHoursBetween,
            NextAllowedAt(items, now), block is null ? null : RegistrationRules.Error(block).Message,
            progress.DemoRequiredSessions is not null, items);
    }

    public async Task<AnnouncementPreview> PreviewAsync(Guid activityId, AnnouncementInput input, CancellationToken ct)
    {
        var data = Validate(input);
        var activity = await activities.RequireAsync(activityId, false, false, ct);
        var (recipients, title, message) = await ComposeAsync(activity, data, clock.GetUtcNow(), ct);
        return new(recipients.Count, title, message);
    }

    public Task<AnnouncementDto> SendAsync(Guid adminId, Guid activityId, AnnouncementInput input, CancellationToken ct)
    {
        var data = Validate(input);
        return transaction.RunAsync(async token =>
        {
            // The activity row lock serializes organizers, so the limits also hold for simultaneous requests.
            var activity = await activities.RequireAsync(activityId, false, true, token);
            var now = clock.GetUtcNow();
            var sent = await repository.ListAsync(activityId, token);
            if (sent.Count >= policy.MaxPerActivity)
                throw new AppException("ANNOUNCEMENT_LIMIT", $"Mỗi đợt chỉ gửi được {policy.MaxPerActivity} thông báo.");
            if (NextAllowedAt(sent, now) is { } next)
                throw new AppException("ANNOUNCEMENT_TOO_SOON",
                    $"Hai lần gửi cách nhau ít nhất {policy.MinHoursBetween} giờ. Gửi tiếp được từ {Local(next)}.");

            var (recipients, title, message) = await ComposeAsync(activity, data, now, token);
            if (recipients.Count == 0)
                throw new AppException("ANNOUNCEMENT_NO_RECIPIENTS", "Không có sinh viên nào phù hợp để gửi.");

            var announcement = new ActivityAnnouncement
            {
                ActivityId = activityId, Kind = data.Kind!.Value, Faculty = data.Faculty, ClassName = data.ClassName,
                OnlyMissingSessions = data.OnlyMissingSessions, Note = data.Note, RecipientCount = recipients.Count,
                SentBy = adminId, SentAt = now
            };
            await repository.AddAsync(announcement, token);
            await notifications.NotifyUsersAsync(recipients, NotificationType.ActivityAnnouncement, title, message,
                "activity", activityId, token);
            return (await repository.ListAsync(activityId, token)).Single(x => x.Id == announcement.Id);
        }, ct);
    }

    private async Task<(IReadOnlyList<Guid> Recipients, string Title, string Message)> ComposeAsync(
        LaborActivity activity, AnnouncementInput data, DateTimeOffset now, CancellationToken ct)
    {
        var schedule = $"Đợt \"{activity.Title}\" bắt đầu lúc {Local(activity.StartAt)} tại {activity.Location}";
        var note = data.Note is null ? "" : $"\nLời nhắn: {data.Note}";
        if (data.Kind == AnnouncementKind.Participants)
        {
            if (activity.Status is not (ActivityStatus.Open or ActivityStatus.Closed))
                throw new AppException("ANNOUNCEMENT_NOT_ALLOWED", "Chỉ gửi được cho đợt đã mở và chưa hoàn tất hoặc bị hủy.");
            if (now >= activity.StartAt) throw RegistrationRules.Started();
            return (await repository.FindParticipantsAsync(activity.Id, ct), "Nhắn từ cán bộ về đợt lao động của bạn",
                schedule + "." + note);
        }

        var registered = await activityRepository.CountRegistrationsAsync(activity.Id, ct);
        if (InvitationBlock(activity, registered, now) is { } block) throw RegistrationRules.Error(block);
        var recipients = await repository.FindInviteesAsync(activity,
            new(data.Faculty, data.ClassName, data.OnlyMissingSessions ? progress.DemoRequiredSessions : null), now, ct);
        var credit = activity.CreditSessions is { } sessions ? $", công nhận {sessions} buổi" : "";
        var deadline = activity.RegistrationDeadline is { } until ? $" Hạn đăng ký {Local(until)}." : "";
        return (recipients, "Mời đăng ký đợt lao động",
            $"{schedule}{credit}, còn {activity.Capacity - registered} chỗ.{deadline}{note}");
    }

    private AnnouncementInput Validate(AnnouncementInput input)
    {
        var validation = new InputValidation();
        if (input.Kind is not { } kind || !Enum.IsDefined(kind)) validation.Add("kind", "Chọn nhóm người nhận.");
        var note = Normalize(input.Note);
        if (note?.Length > MaxNoteLength) validation.Add("note", $"Lời nhắn tối đa {MaxNoteLength} ký tự.");
        var faculty = Normalize(input.Faculty);
        if (faculty?.Length > 120) validation.Add("faculty", "Khoa tối đa 120 ký tự.");
        var className = Normalize(input.ClassName);
        if (className?.Length > 100) validation.Add("className", "Lớp tối đa 100 ký tự.");
        if (input is { Kind: AnnouncementKind.Invitation, OnlyMissingSessions: true } && progress.DemoRequiredSessions is null)
            validation.Add("onlyMissingSessions", "Chưa cấu hình số buổi phải đạt nên không lọc được người thiếu buổi.");
        validation.Check();
        // Filters only narrow an invitation; participants are always addressed together.
        return input.Kind == AnnouncementKind.Participants
            ? new(input.Kind, Note: note)
            : new(input.Kind, faculty, className, input.OnlyMissingSessions, note);
    }

    private static string? InvitationBlock(LaborActivity activity, int registered, DateTimeOffset now) =>
        RegistrationRules.ActivityBlock(activity.Status, activity.StartAt, activity.Capacity, registered, now,
            activity.RegistrationDeadline, activity.EnrollmentMode);

    private DateTimeOffset? NextAllowedAt(IReadOnlyList<AnnouncementDto> sent, DateTimeOffset now)
    {
        if (sent.Count == 0) return null;
        var next = sent.Max(x => x.SentAt).AddHours(policy.MinHoursBetween);
        return next > now ? next : null;
    }

    private static string? Normalize(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private static string Local(DateTimeOffset value) => $"{value.ToOffset(VietnamTime.Offset):HH:mm 'ngày' dd/MM/yyyy}";
}
