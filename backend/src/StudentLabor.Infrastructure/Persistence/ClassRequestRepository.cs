using Microsoft.EntityFrameworkCore;
using Npgsql;
using StudentLabor.Application;
using StudentLabor.Application.Features.ClassRequests;
using StudentLabor.Domain;

namespace StudentLabor.Infrastructure.Persistence;

public sealed class ClassRequestRepository(LaborDbContext db) : IClassRequestRepository
{
    public async Task<ClassRegistrationRequest?> FindAsync(Guid id, bool lockRow, CancellationToken ct)
    {
        if (!lockRow) return await db.ClassRequests.AsNoTracking().SingleOrDefaultAsync(x => x.Id == id, ct);
        var rows = await db.ClassRequests.FromSqlInterpolated(
            $"""SELECT * FROM class_registration_requests WHERE "Id" = {id} FOR UPDATE""").ToListAsync(ct);
        return rows.SingleOrDefault();
    }

    public Task AddAsync(ClassRegistrationRequest request, CancellationToken ct)
    {
        db.ClassRequests.Add(request);
        return Task.CompletedTask;
    }

    public async Task<IReadOnlyList<ClassRequestMember>> MembersAsync(Guid requestId, CancellationToken ct) =>
        await db.ClassRequestMembers.Where(x => x.RequestId == requestId).ToListAsync(ct);

    public Task AddMembersAsync(IEnumerable<ClassRequestMember> members, CancellationToken ct)
    {
        db.ClassRequestMembers.AddRange(members);
        return Task.CompletedTask;
    }

    public Task RemoveMembersAsync(IEnumerable<ClassRequestMember> members, CancellationToken ct)
    {
        db.ClassRequestMembers.RemoveRange(members);
        return Task.CompletedTask;
    }

    public Task AddEventAsync(ClassRequestEvent item, CancellationToken ct)
    {
        db.ClassRequestEvents.Add(item);
        return Task.CompletedTask;
    }

    public async Task<IReadOnlyList<Student>> FindClassmatesAsync(string className, IReadOnlyCollection<Guid> ids,
        CancellationToken ct) =>
        ids.Count == 0 ? [] : await db.Students.AsNoTracking()
            .Where(x => x.ClassName == className && ids.Contains(x.Id)).ToListAsync(ct);

    public async Task<Page<ClassmateDto>> SearchClassmatesAsync(string className, string? search, int page,
        CancellationToken ct)
    {
        var query = db.Students.AsNoTracking().Where(x => x.ClassName == className && x.LockedAt == null);
        if (!string.IsNullOrEmpty(search))
        {
            var pattern = PostgresSearch.Pattern(search);
            query = query.Where(x => EF.Functions.ILike(x.StudentCode, pattern, "\\") ||
                EF.Functions.ILike(x.FullName, pattern, "\\"));
        }
        // Only the fields a representative needs: no email, phone, health or reduction data.
        var rows = await query.OrderBy(x => x.StudentCode).ThenBy(x => x.Id)
            .Select(x => new ClassmateDto(x.Id, x.StudentCode, x.FullName, x.ClassName))
            .Skip(Page<ClassmateDto>.Offset(page)).Take(Page<ClassmateDto>.Size + 1).ToListAsync(ct);
        return Page<ClassmateDto>.From(rows, page);
    }

    public async Task<Page<ClassRequestSummary>> ListAsync(Guid? representativeStudentId, ClassRequestStatus? status,
        int page, CancellationToken ct)
    {
        var requests = db.ClassRequests.AsNoTracking();
        requests = representativeStudentId is { } owner
            ? requests.Where(x => x.RepresentativeStudentId == owner)
            : requests.Where(x => x.Status != ClassRequestStatus.Draft);
        if (status is { } value) requests = requests.Where(x => x.Status == value);
        requests = requests.OrderByDescending(x => x.UpdatedAt).ThenBy(x => x.Id)
            .Skip(Page<ClassRequestSummary>.Offset(page)).Take(Page<ClassRequestSummary>.Size + 1);
        return Page<ClassRequestSummary>.From(await Summaries(requests).ToListAsync(ct), page);
    }

    public Task<ClassRequestSummary?> SummaryAsync(Guid id, CancellationToken ct) =>
        Summaries(db.ClassRequests.AsNoTracking().Where(x => x.Id == id)).SingleOrDefaultAsync(ct);

    private IQueryable<ClassRequestSummary> Summaries(IQueryable<ClassRegistrationRequest> requests) =>
        from request in requests
        join student in db.Students on request.RepresentativeStudentId equals student.Id
        orderby request.UpdatedAt descending, request.Id
        select new ClassRequestSummary(request.Id, request.Title, request.ClassName, request.Faculty,
            student.StudentCode, student.FullName, request.PreferredDate, request.PreferredSession, request.PreferredWork,
            request.Status, db.ClassRequestMembers.Count(x => x.RequestId == request.Id), request.UpdatedAt,
            request.SubmittedAt, request.ActivityId);

    public async Task<IReadOnlyList<ClassRequestMemberDto>> MemberDetailsAsync(Guid requestId, Guid? activityId,
        CancellationToken ct) =>
        await (from member in db.ClassRequestMembers.AsNoTracking()
               join student in db.Students on member.StudentId equals student.Id
               where member.RequestId == requestId
               orderby student.StudentCode
               select new ClassRequestMemberDto(student.Id, student.StudentCode, student.FullName, student.ClassName,
                   member.EnrollmentCode, null,
                   activityId == null ? null : db.Registrations
                       .Where(x => x.ActivityId == activityId && x.StudentId == student.Id)
                       .OrderByDescending(x => x.RegisteredAt)
                       .Select(x => (RegistrationStatus?)x.Status)
                       .FirstOrDefault(),
                   student.Gender))
            .ToListAsync(ct);

    public async Task<IReadOnlyList<ClassRequestEventDto>> EventsAsync(Guid requestId, CancellationToken ct) =>
        await (from item in db.ClassRequestEvents.AsNoTracking()
               join user in db.Users on item.ActorUserId equals user.Id
               join student in db.Students on user.Id equals student.UserId into students
               from student in students.DefaultIfEmpty()
               where item.RequestId == requestId
               orderby item.At, item.Id
               select new ClassRequestEventDto(item.Action,
                   user.Role == UserRole.Admin ? "Cán bộ " + user.Username : student!.FullName,
                   item.MemberCount, item.Reason, item.At))
            .ToListAsync(ct);

    public Task<int> CountOutsideClassAsync(Guid activityId, string className, CancellationToken ct) =>
        (from registration in RegistrationRepository.NotCancelled(db)
         join student in db.Students on registration.StudentId equals student.Id
         where registration.ActivityId == activityId && student.ClassName != className
         select registration.Id).CountAsync(ct);

    public async Task<ClassRequestOwner?> FindByActivityAsync(Guid activityId, CancellationToken ct) =>
        await (from request in db.ClassRequests.AsNoTracking()
               join student in db.Students on request.RepresentativeStudentId equals student.Id
               where request.ActivityId == activityId
               select new ClassRequestOwner(request.Id, student.UserId, request.ClassName))
            .SingleOrDefaultAsync(ct);

    public async Task<Student?> LockStudentAsync(Guid studentId, CancellationToken ct) =>
        (await db.Students.FromSqlInterpolated($"""SELECT * FROM students WHERE "Id" = {studentId} FOR UPDATE""")
            .ToListAsync(ct)).SingleOrDefault();

    public Task<Student?> FindRepresentativeAsync(string className, Guid exceptStudentId, CancellationToken ct) =>
        db.Students.AsNoTracking().SingleOrDefaultAsync(
            x => x.ClassName == className && x.IsClassRepresentative && x.Id != exceptStudentId, ct);

    public async Task SaveRepresentativeAsync(CancellationToken ct)
    {
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException exception) when (exception.InnerException is PostgresException
                                                  {
                                                      SqlState: PostgresErrorCodes.UniqueViolation,
                                                      ConstraintName: "ux_students_class_representative"
                                                  })
        {
            throw new AppException("CLASS_REPRESENTATIVE_EXISTS", "Lớp này vừa được cấp lớp phó khác. Hãy tải lại trang.");
        }
    }

    public Task FlushAsync(CancellationToken ct) => db.SaveChangesAsync(ct);
}
