using Microsoft.EntityFrameworkCore;
using StudentLabor.Application;
using StudentLabor.Application.Features.Identity;
using StudentLabor.Domain;

namespace StudentLabor.Infrastructure.Persistence;

public sealed class EmailOtpRepository(LaborDbContext db) : IEmailOtpRepository
{
    public async Task<StudentRecoveryTarget?> FindStudentForRecoveryAsync(
        string studentCode, DateTimeOffset now, CancellationToken ct)
    {
        var row = await (from student in db.Students.AsNoTracking()
                         join account in db.Users.AsNoTracking() on student.UserId equals account.Id
                         where student.StudentCode == studentCode && account.Role == UserRole.Student
                         select new { student, account }).SingleOrDefaultAsync(ct);
        if (row is null) return null;

        var otp = await db.EmailPasswordResetOtps.AsNoTracking()
            .SingleOrDefaultAsync(x => x.StudentId == row.student.Id, ct);
        return await BuildTargetAsync(row.student, row.account, otp, now, ct);
    }

    public async Task<StudentRecoveryTarget?> LockStudentForRecoveryAsync(
        string studentCode, DateTimeOffset now, CancellationToken ct)
    {
        var students = await db.Students.FromSqlInterpolated(
            $"""SELECT * FROM students WHERE "StudentCode" = {studentCode} FOR UPDATE""")
            .ToListAsync(ct);
        var student = students.SingleOrDefault();
        if (student is null) return null;

        var account = await db.Users.SingleOrDefaultAsync(x => x.Id == student.UserId && x.Role == UserRole.Student, ct);
        if (account is null) return null;

        var otp = await db.EmailPasswordResetOtps.SingleOrDefaultAsync(x => x.StudentId == student.Id, ct);
        return await BuildTargetAsync(student, account, otp, now, ct);
    }

    public async Task<StudentRecoveryTarget?> LockStudentByResetTokenHashAsync(
        string resetTokenHash, DateTimeOffset now, CancellationToken ct)
    {
        var studentId = await db.EmailPasswordResetOtps.AsNoTracking()
            .Where(x => x.ResetTokenHash == resetTokenHash)
            .Select(x => (Guid?)x.StudentId)
            .SingleOrDefaultAsync(ct);
        if (studentId is not { } id) return null;

        var students = await db.Students.FromSqlInterpolated(
            $"""SELECT * FROM students WHERE "Id" = {id} FOR UPDATE""")
            .ToListAsync(ct);
        var student = students.SingleOrDefault();
        if (student is null) return null;

        var account = await db.Users.SingleOrDefaultAsync(x => x.Id == student.UserId && x.Role == UserRole.Student, ct);
        if (account is null) return null;

        var otp = await db.EmailPasswordResetOtps.SingleOrDefaultAsync(
            x => x.StudentId == student.Id && x.ResetTokenHash == resetTokenHash, ct);
        return await BuildTargetAsync(student, account, otp, now, ct);
    }

    public async Task<bool> IsSchoolEmailUniqueAsync(string schoolEmail, Guid excludeStudentId, CancellationToken ct)
    {
        var normalized = schoolEmail.Trim().ToLowerInvariant();
        return !await db.Students.AsNoTracking().AnyAsync(
            x => x.Id != excludeStudentId && x.SchoolEmail != null && x.SchoolEmail.ToLower() == normalized, ct);
    }

    public Task AddOtpAsync(EmailPasswordResetOtp otp, CancellationToken ct)
    {
        db.EmailPasswordResetOtps.Add(otp);
        return Task.CompletedTask;
    }

    public async Task RevokeActiveForStudentAsync(Guid studentId, DateTimeOffset now, CancellationToken ct)
    {
        var otp = await db.EmailPasswordResetOtps.SingleOrDefaultAsync(x => x.StudentId == studentId, ct);
        otp?.Revoke(now);
    }

    public async Task RemoveAdminResetRequestAsync(Guid studentId, CancellationToken ct)
    {
        var request = await db.PasswordResets.SingleOrDefaultAsync(x => x.StudentId == studentId, ct);
        if (request is not null) db.PasswordResets.Remove(request);
    }

    public async Task SaveChangesAsync(CancellationToken ct)
    {
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateConcurrencyException)
        {
            throw new AppException("RECOVERY_CHANGED", "Yêu cầu xác thực đã thay đổi. Vui lòng thử lại.", 409);
        }
    }

    private async Task<StudentRecoveryTarget> BuildTargetAsync(
        Student student, UserAccount account, EmailPasswordResetOtp? otp, DateTimeOffset now, CancellationToken ct)
    {
        var emailIsUnique = !string.IsNullOrWhiteSpace(student.SchoolEmail) &&
            await IsSchoolEmailUniqueAsync(student.SchoolEmail, student.Id, ct);
        var hasActiveAdminCode = await db.PasswordResets.AsNoTracking().AnyAsync(
            x => x.StudentId == student.Id && x.CodeHash != null && x.ExpiresAt > now, ct);
        return new StudentRecoveryTarget(student, account, emailIsUnique, hasActiveAdminCode, otp);
    }
}
