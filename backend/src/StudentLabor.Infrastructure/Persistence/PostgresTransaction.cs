using System.Data;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using StudentLabor.Application;
using StudentLabor.Application.Features.Activities;

namespace StudentLabor.Infrastructure.Persistence;

public sealed class PostgresTransaction(LaborDbContext db) : ITransaction
{
    public async Task<T> RunAsync<T>(Func<CancellationToken, Task<T>> operation, CancellationToken ct)
    {
        if (db.Database.CurrentTransaction is not null)
        {
            // Nested use (inside the audit filter): flush as an own transaction would, but leave the commit to the outer one.
            var nested = await operation(ct);
            await db.SaveChangesAsync(ct);
            return nested;
        }

        try
        {
            await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted, ct);
            var result = await operation(ct);
            await db.SaveChangesAsync(ct);
            await transaction.CommitAsync(ct);
            return result;
        }
        catch (Exception exception) when (exception is PostgresException or DbUpdateException)
        {
            var postgres = exception as PostgresException ?? exception.InnerException as PostgresException;
            if (postgres?.SqlState is PostgresErrorCodes.DeadlockDetected or PostgresErrorCodes.SerializationFailure
                or PostgresErrorCodes.LockNotAvailable)
                throw new AppException("CONCURRENT_UPDATE", "Có yêu cầu khác đang cập nhật dữ liệu. Vui lòng thử lại.", 409);
            throw;
        }
    }
}
