using Microsoft.EntityFrameworkCore;
using Npgsql;
using StudentLabor.Application;
using StudentLabor.Application.Features.Identity;
using StudentLabor.Domain;

namespace StudentLabor.Infrastructure.Persistence;

public sealed class IdentityRepository(LaborDbContext db) : IIdentityRepository
{
    public Task<UserAccount?> FindAccountAsync(string username, CancellationToken ct) =>
        db.Users.AsNoTracking().SingleOrDefaultAsync(x => x.Username == username, ct);

    public Task<UserAccount?> FindAccountAsync(Guid id, CancellationToken ct) =>
        db.Users.AsNoTracking().SingleOrDefaultAsync(x => x.Id == id, ct);

    public Task<UserAccount?> FindTrackedAccountAsync(Guid id, CancellationToken ct) =>
        db.Users.SingleOrDefaultAsync(x => x.Id == id, ct);

    public Task<Student?> FindStudentByUserAsync(Guid userId, CancellationToken ct) =>
        (from student in db.Students.AsNoTracking()
         join account in db.Users on student.UserId equals account.Id
         where student.UserId == userId && account.Role == UserRole.Student
         select student).SingleOrDefaultAsync(ct);

    public Task<Student?> FindStudentAsync(Guid id, CancellationToken ct) =>
        db.Students.SingleOrDefaultAsync(x => x.Id == id, ct);

    public async Task<Page<StudentDto>> ListStudentsAsync(string? search, int page, CancellationToken ct,
        string? faculty = null, string? className = null)
    {
        if (search?.Length > 150)
            throw AppException.Invalid(new() { ["search"] = ["Tìm kiếm tối đa 150 ký tự."] });
        if (faculty?.Length > 120)
            throw AppException.Invalid(new() { ["faculty"] = ["Tên khoa tối đa 120 ký tự."] });
        if (className?.Length > 100)
            throw AppException.Invalid(new() { ["className"] = ["Tên lớp tối đa 100 ký tự."] });
        var query = db.Students.AsNoTracking();
        if (!string.IsNullOrEmpty(search))
        {
            var pattern = PostgresSearch.Pattern(search);
            query = query.Where(x => EF.Functions.ILike(x.StudentCode, pattern, "\\") ||
                EF.Functions.ILike(x.FullName, pattern, "\\"));
        }
        if (!string.IsNullOrEmpty(faculty))
        {
            var facultyLower = faculty.ToLowerInvariant();
            query = query.Where(x => x.Faculty.ToLower() == facultyLower);
        }
        if (!string.IsNullOrEmpty(className))
        {
            var classLower = className.ToLowerInvariant();
            query = query.Where(x => x.ClassName.ToLower() == classLower);
        }
        var totalCount = await query.CountAsync(ct);
        var rows = await (from student in query
                          orderby student.StudentCode
                          select new StudentDto(student.Id, student.StudentCode, student.FullName,
                              student.ClassName, student.Faculty,
                              (from registration in db.Registrations
                               join result in db.Results on registration.Id equals result.RegistrationId
                               where registration.StudentId == student.Id && registration.Status == RegistrationStatus.Completed &&
                                   result.RecognizedSessions == null
                               select result.RecognizedHours).Sum() ?? 0,
                              db.SessionCredits.Where(x => x.StudentId == student.Id).Sum(x => (decimal?)x.Sessions) ?? 0m,
                              student.Major, student.Cohort, null, null, null, null, null, null, false, student.Gender,
                              null, student.LockedAt, student.LockReason))
            .Skip(Page<StudentDto>.Offset(page)).Take(Page<StudentDto>.Size + 1).ToListAsync(ct);
        return Page<StudentDto>.From(rows, page, totalCount);
    }

    public async Task AddStudentAsync(UserAccount account, Student student, CancellationToken ct)
    {
        db.Users.Add(account);
        db.Students.Add(student);
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException error) when (error.InnerException is PostgresException
        { SqlState: PostgresErrorCodes.UniqueViolation } postgres)
        {
            throw postgres.ConstraintName switch
            {
                "ux_users_username" => new AppException("USERNAME_EXISTS", "Tên đăng nhập đã được sử dụng."),
                "ux_students_code" => new AppException("STUDENT_CODE_EXISTS", "Mã sinh viên đã tồn tại."),
                _ => error
            };
        }
    }

    public async Task SaveStudentAsync(CancellationToken ct)
    {
        try { await db.SaveChangesAsync(ct); }
        catch (DbUpdateConcurrencyException)
        {
            throw new AppException("ACCOUNT_CHANGED", "Tài khoản vừa được thay đổi ở nơi khác. Vui lòng tải lại và thử lại.");
        }
    }

    public async Task<StudentReferenceUsage> GetStudentUsageAsync(Guid studentId, Guid userId, CancellationToken ct)
    {
        var registrations = await db.Registrations.AsNoTracking().CountAsync(x => x.StudentId == studentId, ct);
        var sessionCredits = await db.SessionCredits.AsNoTracking().CountAsync(x => x.StudentId == studentId, ct);
        var reductions = await db.Reductions.AsNoTracking().CountAsync(x => x.StudentId == studentId, ct)
            + await db.ReductionDecisions.AsNoTracking().CountAsync(x => x.StudentId == studentId, ct);
        var certificates = await db.Certificates.AsNoTracking().CountAsync(x => x.StudentId == studentId, ct);
        var feedback = await db.Feedback.AsNoTracking().CountAsync(x => x.StudentId == studentId, ct);
        var corrections = await db.Corrections.AsNoTracking().CountAsync(x => x.StudentId == studentId, ct);
        var classRequests = await db.ClassRequests.AsNoTracking().CountAsync(x => x.RepresentativeStudentId == studentId, ct)
            + await db.ClassRequestMembers.AsNoTracking().CountAsync(x => x.StudentId == studentId, ct)
            + await db.ClassRequestEvents.AsNoTracking().CountAsync(x => x.ActorUserId == userId, ct);
        var passwordRecovery = await db.PasswordResets.AsNoTracking().CountAsync(x => x.StudentId == studentId, ct)
            + await db.EmailPasswordResetOtps.AsNoTracking().CountAsync(x => x.StudentId == studentId, ct);
        var notifications = await db.Notifications.AsNoTracking().CountAsync(x => x.UserId == userId, ct);
        var aiActivity = await db.Set<Conversation>().AsNoTracking().CountAsync(x => x.UserId == userId, ct)
            + await db.Set<PendingAction>().AsNoTracking().CountAsync(x => x.UserId == userId, ct);
        var staffAuditRefs =
            await db.AuditLogs.AsNoTracking().CountAsync(x => x.ActorId == userId, ct)
            + await db.Activities.AsNoTracking().CountAsync(x => x.CreatedBy == userId || x.CancelledBy == userId, ct)
            + await db.Registrations.AsNoTracking().CountAsync(x => x.AssignedBy == userId || x.RemovedBy == userId, ct)
            + await db.Feedback.AsNoTracking().CountAsync(x => x.RepliedBy == userId, ct)
            + await db.ParticipationReviews.AsNoTracking().CountAsync(x => x.ReviewedBy == userId, ct)
            + await db.Attendances.AsNoTracking().CountAsync(x =>
                x.MarkedBy == userId || x.CheckedInBy == userId || x.CheckedOutBy == userId, ct)
            + await db.Results.AsNoTracking().CountAsync(x => x.ConfirmedBy == userId, ct)
            + await db.SessionCredits.AsNoTracking().CountAsync(x => x.RecordedBy == userId, ct)
            + await db.Reductions.AsNoTracking().CountAsync(x => x.DecidedBy == userId, ct)
            + await db.ReductionDecisions.AsNoTracking().CountAsync(x => x.DecidedBy == userId, ct)
            + await db.Certificates.AsNoTracking().CountAsync(x =>
                x.IssuedBy == userId || x.CollectedBy == userId || x.RevokedBy == userId, ct)
            + await db.Announcements.AsNoTracking().CountAsync(x => x.SentBy == userId, ct)
            + await db.Notices.AsNoTracking().CountAsync(x => x.CreatedBy == userId, ct)
            + await db.Corrections.AsNoTracking().CountAsync(x => x.CreatedBy == userId || x.DecidedBy == userId, ct)
            + await db.PasswordResets.AsNoTracking().CountAsync(x => x.IssuedBy == userId, ct)
            + await db.Students.AsNoTracking().CountAsync(x => x.SchoolEmailVerifiedBy == userId, ct);

        return new StudentReferenceUsage(registrations, sessionCredits, reductions, certificates, feedback,
            corrections, classRequests, passwordRecovery, notifications, aiActivity, staffAuditRefs);
    }

    public async Task RemoveStudentAndAccountAsync(Guid studentId, Guid userId, CancellationToken ct)
    {
        var student = await db.Students.SingleOrDefaultAsync(x => x.Id == studentId, ct);
        var account = await db.Users.SingleOrDefaultAsync(x => x.Id == userId, ct);
        try
        {
            if (student is not null)
            {
                db.Students.Remove(student);
                await db.SaveChangesAsync(ct);
            }
            if (account is not null)
            {
                db.Users.Remove(account);
                await db.SaveChangesAsync(ct);
            }
        }
        catch (DbUpdateException error) when (error.InnerException is PostgresException
        { SqlState: PostgresErrorCodes.ForeignKeyViolation })
        {
            throw new AppException("STUDENT_IN_USE",
                "Sinh viên đang có dữ liệu liên quan nên không thể xóa. Hãy dùng chức năng \"Khóa tài khoản\" để bảo toàn lịch sử.", 409);
        }
    }
}

internal static class PostgresSearch
{
    public static string Pattern(string text) =>
        "%" + text.Replace("\\", "\\\\").Replace("%", "\\%").Replace("_", "\\_") + "%";
}
