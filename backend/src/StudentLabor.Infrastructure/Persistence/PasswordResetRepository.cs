using Microsoft.EntityFrameworkCore;
using StudentLabor.Application;
using StudentLabor.Application.Features.Identity;
using StudentLabor.Domain;

namespace StudentLabor.Infrastructure.Persistence;

public sealed class PasswordResetRepository(LaborDbContext db) : IPasswordResetRepository
{
    // One statement for unknown, duplicate and new requests. A public request cannot replace an issued code.
    public async Task<bool> RequestAsync(string studentCode, DateTimeOffset now, CancellationToken ct) =>
        await db.Database.ExecuteSqlInterpolatedAsync($"""
            INSERT INTO password_reset_requests ("Id", "StudentId", "SubmittedAt")
            SELECT {Guid.NewGuid()}, s."Id", {now}
            FROM students s JOIN users u ON s."UserId" = u."Id"
            WHERE s."StudentCode" = {studentCode} AND u."Role" = 'Student' AND s."LockedAt" IS NULL
            ON CONFLICT ("StudentId") DO NOTHING
            """, ct) > 0;

    public async Task<Page<PasswordResetRow>> ListAsync(int page, DateTimeOffset now, CancellationToken ct)
    {
        var rows = await (from request in db.PasswordResets
                          join student in db.Students on request.StudentId equals student.Id
                          orderby request.SubmittedAt, request.Id
                          select new PasswordResetRow(request.Id, student.Id, student.StudentCode, student.FullName,
                              student.ClassName, request.SubmittedAt, request.ExpiresAt, request.ExpiresAt > now))
            .Skip(Page<PasswordResetRow>.Offset(page)).Take(Page<PasswordResetRow>.Size + 1).ToListAsync(ct);
        return Page<PasswordResetRow>.From(rows, page);
    }

    public Task<PasswordResetRequest?> FindAsync(Guid id, CancellationToken ct) =>
        db.PasswordResets.SingleOrDefaultAsync(x => x.Id == id, ct);

    public async Task<(PasswordResetRequest Request, UserAccount Account)?> FindStudentRequestAsync(
        string studentCode, CancellationToken ct)
    {
        var row = await (from request in db.PasswordResets
                         join student in db.Students on request.StudentId equals student.Id
                         join account in db.Users on student.UserId equals account.Id
                         where student.StudentCode == studentCode && account.Role == UserRole.Student && student.LockedAt == null
                         select new { request, account }).SingleOrDefaultAsync(ct);
        return row is null ? null : (row.request, row.account);
    }

    public async Task SaveAsync(PasswordResetRequest request, bool remove, CancellationToken ct)
    {
        // CodeHash is a concurrency token. Password, session version and code consumption commit together.
        if (remove) db.PasswordResets.Remove(request);
        try { await db.SaveChangesAsync(ct); }
        catch (DbUpdateConcurrencyException)
        {
            throw new AppException("RESET_CHANGED", "Yêu cầu đã được xử lý hoặc thay đổi. Vui lòng kiểm tra lại.");
        }
    }

    public Task<bool> IsCurrentSessionAsync(Guid userId, int version, CancellationToken ct) =>
        db.Users.AnyAsync(x => x.Id == userId && x.SessionVersion == version, ct);
}
