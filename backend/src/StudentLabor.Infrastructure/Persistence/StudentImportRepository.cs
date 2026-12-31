using Microsoft.EntityFrameworkCore;
using Npgsql;
using StudentLabor.Application;
using StudentLabor.Application.Features.Identity;
using StudentLabor.Domain;

namespace StudentLabor.Infrastructure.Persistence;

public sealed class StudentImportRepository(LaborDbContext db) : IStudentImportRepository
{
    public async Task<HashSet<string>> FindExistingStudentCodesAsync(
        IReadOnlyCollection<string> studentCodes, CancellationToken ct)
    {
        if (studentCodes.Count == 0) return [];
        var list = studentCodes.ToArray();
        var existing = await db.Students.AsNoTracking()
            .Where(x => list.Contains(x.StudentCode))
            .Select(x => x.StudentCode)
            .ToListAsync(ct);
        return new HashSet<string>(existing, StringComparer.OrdinalIgnoreCase);
    }

    public async Task<HashSet<string>> FindExistingUsernamesAsync(
        IReadOnlyCollection<string> usernames, CancellationToken ct)
    {
        if (usernames.Count == 0) return [];
        var list = usernames.ToArray();
        var existing = await db.Users.AsNoTracking()
            .Where(x => list.Contains(x.Username))
            .Select(x => x.Username)
            .ToListAsync(ct);
        return new HashSet<string>(existing, StringComparer.OrdinalIgnoreCase);
    }

    public async Task AddBatchAsync(IReadOnlyList<(UserAccount Account, Student Student)> items, CancellationToken ct)
    {
        foreach (var (account, student) in items)
        {
            db.Users.Add(account);
            db.Students.Add(student);
        }

        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException error) when (error.InnerException is PostgresException
        { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            throw new AppException(
                "IMPORT_CONFLICT",
                "Có mã sinh viên hoặc tên đăng nhập vừa bị trùng trong hệ thống. Toàn bộ lần nhập đã bị hủy.",
                409);
        }
    }
}
