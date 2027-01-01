using Microsoft.EntityFrameworkCore;
using Npgsql;
using StudentLabor.Application;
using StudentLabor.Application.Features.Feedback;
using StudentLabor.Domain;

namespace StudentLabor.Infrastructure.Persistence;

public sealed class FeedbackRepository(LaborDbContext db) : IFeedbackRepository
{
    public async Task<Page<FeedbackItem>> ListAsync(Guid? studentId, bool? replied, int page, CancellationToken ct)
    {
        var query = db.Feedback.AsNoTracking();
        if (studentId.HasValue) query = query.Where(x => x.StudentId == studentId);
        if (replied.HasValue) query = query.Where(x => x.RepliedAt.HasValue == replied);
        var rows = await (from item in query
                          join student in db.Students on item.StudentId equals student.Id
                          join activity in db.Activities on item.ActivityId equals activity.Id into activities
                          from activity in activities.DefaultIfEmpty()
                          orderby item.SubmittedAt descending, item.Id
                          select new FeedbackItem(item.Id, student.StudentCode, student.FullName, item.ActivityId,
                              activity.Title, item.Rating, item.Message, item.SubmittedAt, item.Reply, item.RepliedAt, studentId == null ? student.Id : null))
            .Skip(Page<FeedbackItem>.Offset(page)).Take(Page<FeedbackItem>.Size + 1).ToListAsync(ct);
        return Page<FeedbackItem>.From(rows, page);
    }

    public Task<bool> CanReviewAsync(Guid activityId, Guid registrationId, CancellationToken ct) =>
        (from registration in db.Registrations
         join activity in db.Activities on registration.ActivityId equals activity.Id
         where registration.Id == registrationId && registration.ActivityId == activityId
         select ParticipationReview.CanReview(activity.Status, registration.Status)).SingleOrDefaultAsync(ct);

    public async Task AddAsync(StudentFeedback item, CancellationToken ct)
    {
        db.Feedback.Add(item);
        await db.SaveChangesAsync(ct);
    }

    public async Task AddReviewAsync(ParticipationReview review, CancellationToken ct)
    {
        db.ParticipationReviews.Add(review);
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException
            { SqlState: PostgresErrorCodes.UniqueViolation, ConstraintName: "PK_participation_reviews" })
        {
            throw new AppException("ALREADY_REVIEWED", "Sinh viên này đã được đánh giá trong đợt này.");
        }
    }

    public Task<StudentFeedback?> FindAsync(Guid id, CancellationToken ct) =>
        db.Feedback.SingleOrDefaultAsync(x => x.Id == id, ct);

    public async Task SaveReplyAsync(CancellationToken ct)
    {
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateConcurrencyException)
        {
            throw FeedbackService.AlreadyReplied();
        }
    }
}
