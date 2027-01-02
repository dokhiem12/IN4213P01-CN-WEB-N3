using StudentLabor.Application.Features.Identity;
using StudentLabor.Application.Features.Notifications;
using StudentLabor.Domain;

namespace StudentLabor.Application.Features.Feedback;

public sealed record FeedbackInput(string? Message);
public sealed record ReviewInput(int Rating, string? Comment);
public sealed record ReplyInput(string? Reply);
public sealed record FeedbackItem(Guid Id, string StudentCode, string FullName, Guid? ActivityId,
    string? ActivityTitle, int? Rating, string? Message, DateTimeOffset SubmittedAt, string? Reply, DateTimeOffset? RepliedAt, Guid? StudentId = null);

public interface IFeedbackRepository
{
    Task<Page<FeedbackItem>> ListAsync(Guid? studentId, bool? replied, int page, CancellationToken ct);
    Task<bool> CanReviewAsync(Guid activityId, Guid registrationId, CancellationToken ct);
    Task AddReviewAsync(ParticipationReview review, CancellationToken ct);
    Task AddAsync(StudentFeedback item, CancellationToken ct);
    Task<StudentFeedback?> FindAsync(Guid id, CancellationToken ct);
    Task SaveReplyAsync(CancellationToken ct);
}

public sealed class FeedbackService(IFeedbackRepository repository, IdentityService identity, TimeProvider clock,
    NotificationService? notifications = null)
{
    public async Task<Page<FeedbackItem>> MineAsync(Guid userId, bool? replied, int page, CancellationToken ct) =>
        await repository.ListAsync((await identity.RequireStudentAsync(userId, ct)).Id, replied, page, ct);

    public Task<Page<FeedbackItem>> InboxAsync(bool? replied, int page, CancellationToken ct) =>
        repository.ListAsync(null, replied, page, ct);

    public async Task<FeedbackItem> SubmitAsync(Guid userId, FeedbackInput input, CancellationToken ct)
    {
        var student = await identity.RequireStudentAsync(userId, ct);
        var validation = new InputValidation();
        var message = ValidateText(validation, input.Message, "message");
        validation.Check();
        var item = new StudentFeedback
        {
            StudentId = student.Id, Message = message, SubmittedAt = clock.GetUtcNow()
        };
        await repository.AddAsync(item, ct);
        if (notifications is not null)
        {
            await notifications.NotifyAdminsAsync(
                NotificationType.NewFeedbackReceived,
                "Có góp ý mới từ sinh viên",
                $"Sinh viên {student.FullName} ({student.StudentCode}) vừa gửi góp ý mới.",
                "feedback",
                item.Id,
                ct);
        }
        return new FeedbackItem(
            item.Id, student.StudentCode, student.FullName, null, null, null,
            item.Message, item.SubmittedAt, null, null, null);
    }

    public async Task ReviewAsync(Guid adminId, Guid activityId, Guid registrationId, ReviewInput input, CancellationToken ct)
    {
        var validation = new InputValidation();
        if (input.Rating is < 1 or > 5) validation.Add("rating", "Chọn từ 1 đến 5 sao.");
        var comment = string.IsNullOrWhiteSpace(input.Comment) ? null : ValidateText(validation, input.Comment, "comment");
        validation.Check();
        if (!await repository.CanReviewAsync(activityId, registrationId, ct))
            throw new AppException("REVIEW_UNAVAILABLE", "Chỉ đánh giá sinh viên đã tham gia và có kết quả trong đợt đã hoàn tất.");

        await repository.AddReviewAsync(new ParticipationReview
        {
            RegistrationId = registrationId, Rating = input.Rating, Comment = comment,
            ReviewedBy = adminId, ReviewedAt = clock.GetUtcNow()
        }, ct);
        if (notifications is not null && await notifications.FindRegistrationStudentUserIdAsync(registrationId, ct) is { } studentUserId)
        {
            await notifications.NotifyUserAsync(
                studentUserId,
                NotificationType.FeedbackOrReviewReceived,
                "Cán bộ đã đánh giá lượt tham gia",
                $"Cán bộ đã chấm {input.Rating} sao cho lượt tham gia lao động của bạn.",
                "registration",
                activityId,
                ct);
        }
    }

    public async Task ReplyAsync(Guid adminId, Guid id, ReplyInput input, CancellationToken ct)
    {
        var validation = new InputValidation();
        var reply = ValidateText(validation, input.Reply, "reply");
        validation.Check();
        var item = await repository.FindAsync(id, ct)
            ?? throw AppException.Missing("FEEDBACK_NOT_FOUND", "Không tìm thấy ý kiến này.");
        if (!item.TryReply(adminId, reply, clock.GetUtcNow())) throw AlreadyReplied();
        await repository.SaveReplyAsync(ct);
        if (notifications is not null)
        {
            await notifications.NotifyStudentsAsync(
                [item.StudentId],
                NotificationType.FeedbackOrReviewReceived,
                "Cán bộ đã phản hồi góp ý",
                "Góp ý của bạn đã được cán bộ phản hồi.",
                "feedback",
                item.Id,
                ct);
        }
    }

    public static AppException AlreadyReplied() =>
        new("ALREADY_REPLIED", "Ý kiến này đã được phản hồi. Vui lòng tải lại danh sách.");

    private static string ValidateText(InputValidation validation, string? value, string field)
    {
        var text = validation.Required(value, 1000, field);
        if (text.Contains('\0')) validation.Add(field, "Nội dung chứa ký tự không hợp lệ.");
        return text;
    }
}
