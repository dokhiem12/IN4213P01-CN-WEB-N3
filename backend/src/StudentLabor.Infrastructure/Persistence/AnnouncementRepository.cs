using Microsoft.EntityFrameworkCore;
using StudentLabor.Application.Features.Announcements;
using StudentLabor.Domain;

namespace StudentLabor.Infrastructure.Persistence;

public sealed class AnnouncementRepository(LaborDbContext db) : IAnnouncementRepository
{
    public async Task<IReadOnlyList<Guid>> FindInviteesAsync(LaborActivity activity, InvitationAudience audience,
        DateTimeOffset now, CancellationToken ct)
    {
        var students = db.Students.AsNoTracking().Where(x => x.LockedAt == null);
        string?[] faculties = [activity.EligibleFaculty, audience.Faculty];
        foreach (var faculty in faculties.OfType<string>().Select(x => x.ToUpperInvariant()))
            students = students.Where(x => x.Faculty.ToUpper() == faculty);
        // Students outside the priority class cannot register until the window ends.
        string?[] classes = [activity.EligibleClassName, audience.ClassName, activity.PriorityUntil > now ? activity.PriorityClassName : null];
        foreach (var className in classes.OfType<string>().Select(x => x.ToUpperInvariant()))
            students = students.Where(x => x.ClassName.ToUpper() == className);
        if (activity.GenderEligibility != GenderEligibility.All)
        {
            var gender = activity.GenderEligibility == GenderEligibility.MaleOnly ? StudentGender.Male : StudentGender.Female;
            students = students.Where(x => x.Gender == gender);
        }

        students = students.Where(student =>
            !db.Registrations.Any(x => x.ActivityId == activity.Id && x.StudentId == student.Id &&
                x.Status != RegistrationStatus.Cancelled) &&
            // Same rule as self-registration: only the latest attempt decides whether an organizer removed the student.
            !db.Registrations.Where(x => x.ActivityId == activity.Id && x.StudentId == student.Id)
                .OrderByDescending(x => x.RegisteredAt).ThenBy(x => x.RemovedBy != null)
                .Select(x => x.RemovedBy != null).FirstOrDefault() &&
            !(from registration in db.Registrations
              join other in db.Activities on registration.ActivityId equals other.Id
              where registration.StudentId == student.Id && registration.Status == RegistrationStatus.Registered &&
                  other.EndAt > now && other.StartAt < activity.EndAt && activity.StartAt < other.EndAt
              select registration.Id).Any());

        if (audience.RequiredSessions is { } required)
            students = students.Where(student =>
                (db.SessionCredits.Where(x => x.StudentId == student.Id).Sum(x => (decimal?)x.Sessions) ?? 0) <
                (db.Reductions.Where(x => x.StudentId == student.Id).Select(x => (int?)x.RequiredSessions).FirstOrDefault() ?? required));

        return await students.Select(x => x.UserId).ToListAsync(ct);
    }

    public async Task<IReadOnlyList<Guid>> FindParticipantsAsync(Guid activityId, CancellationToken ct) =>
        await (from registration in db.Registrations.AsNoTracking()
               join student in db.Students on registration.StudentId equals student.Id
               where registration.ActivityId == activityId && registration.Status == RegistrationStatus.Registered &&
                   student.LockedAt == null
               select student.UserId).ToListAsync(ct);

    public async Task<IReadOnlyList<AnnouncementDto>> ListAsync(Guid activityId, CancellationToken ct) =>
        await (from item in db.Announcements.AsNoTracking()
               join sender in db.Users on item.SentBy equals sender.Id
               where item.ActivityId == activityId
               orderby item.SentAt descending, item.Id
               select new AnnouncementDto(item.Id, item.Kind, item.Faculty, item.ClassName, item.OnlyMissingSessions,
                   item.Note, item.RecipientCount, sender.Username, item.SentAt)).ToListAsync(ct);

    public async Task AddAsync(ActivityAnnouncement announcement, CancellationToken ct)
    {
        db.Announcements.Add(announcement);
        await db.SaveChangesAsync(ct);
    }
}
