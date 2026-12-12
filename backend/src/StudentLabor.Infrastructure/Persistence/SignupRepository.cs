using Microsoft.EntityFrameworkCore;
using Npgsql;
using StudentLabor.Application;
using StudentLabor.Application.Features.Identity;
using StudentLabor.Domain;

namespace StudentLabor.Infrastructure.Persistence;

public sealed class SignupRepository(LaborDbContext db, IIdentityRepository identity) : ISignupRepository
{
    public async Task SubmitAsync(StudentSignup signup, CancellationToken ct)
    {
        var username = signup.StudentCode.ToLowerInvariant();
        if (await db.Users.AnyAsync(x => x.Username == username, ct) ||
            await db.Students.AnyAsync(x => x.StudentCode == signup.StudentCode, ct))
            throw Unavailable();

        db.Signups.Add(signup);
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException e) when (e.InnerException is PostgresException
            { SqlState: PostgresErrorCodes.UniqueViolation, ConstraintName: "ux_signups_code" })
        {
            throw Unavailable();
        }
    }

    public async Task<Page<SignupDto>> ListAsync(int page, CancellationToken ct)
    {
        var rows = await db.Signups.AsNoTracking().OrderBy(x => x.SubmittedAt).ThenBy(x => x.Id)
            .Skip(Page<SignupDto>.Offset(page)).Take(Page<SignupDto>.Size + 1)
            .Select(x => new SignupDto(x.Id, x.StudentCode, x.FullName, x.ClassName, x.Faculty, x.Email, x.SubmittedAt))
            .ToListAsync(ct);
        return Page<SignupDto>.From(rows, page);
    }

    public Task<StudentSignup?> FindAsync(Guid id, CancellationToken ct) =>
        db.Signups.SingleOrDefaultAsync(x => x.Id == id, ct);

    public async Task ApproveAsync(StudentSignup signup, UserAccount account, Student student, CancellationToken ct)
    {
        // One SaveChanges transaction consumes the request and creates both records.
        db.Signups.Remove(signup);
        try
        {
            await identity.AddStudentAsync(account, student, ct);
        }
        catch (DbUpdateConcurrencyException) { throw AlreadyReviewed(); }
        catch (DbUpdateException e) when (e.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            throw AlreadyReviewed();
        }
    }

    public async Task RejectAsync(StudentSignup signup, CancellationToken ct)
    {
        db.Signups.Remove(signup);
        try { await db.SaveChangesAsync(ct); }
        catch (DbUpdateConcurrencyException) { throw AlreadyReviewed(); }
    }

    private static AppException Unavailable() =>
        new("SIGNUP_UNAVAILABLE", "Mã sinh viên đã có tài khoản hoặc yêu cầu chờ duyệt. Vui lòng kiểm tra lại hoặc liên hệ cán bộ.");

    private static AppException AlreadyReviewed() =>
        new("SIGNUP_PROCESSED", "Yêu cầu đã được xử lý. Vui lòng tải lại danh sách.");
}
