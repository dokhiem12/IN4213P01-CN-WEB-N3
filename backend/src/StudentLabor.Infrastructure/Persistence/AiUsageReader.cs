using Microsoft.EntityFrameworkCore;
using StudentLabor.Application.Features.AI;
using StudentLabor.Infrastructure.AI;

namespace StudentLabor.Infrastructure.Persistence;

public sealed class AiUsageReader(LaborDbContext db) : IAiUsageReader
{
    public async Task<IReadOnlyList<AiUsageGroup>> ReadAsync(DateTimeOffset fromInclusive, DateTimeOffset toExclusive, CancellationToken ct)
    {
        // Aggregate in PostgreSQL: never load raw prompts, request IDs or individual log rows into the report.
        var rows = await db.Set<AiUsage>().AsNoTracking()
            .Where(x => x.CreatedAt >= fromInclusive && x.CreatedAt < toExclusive)
            .GroupBy(x => new { x.Operation, x.Model })
            .Select(group => new
            {
                group.Key.Operation, group.Key.Model,
                Requests = group.LongCount(), Successes = group.LongCount(x => x.Status == "ok"),
                InputReported = group.LongCount(x => x.InputTokens.HasValue),
                OutputReported = group.LongCount(x => x.OutputTokens.HasValue),
                Input = group.Sum(x => (long?)x.InputTokens), Output = group.Sum(x => (long?)x.OutputTokens)
            }).OrderBy(x => x.Operation).ThenBy(x => x.Model).ToListAsync(ct);
        return rows.Select(row => new AiUsageGroup(row.Operation, row.Model,
            new(row.Requests, row.Successes, row.Requests - row.Successes,
                row.InputReported == 0 ? null : row.Input, row.OutputReported == 0 ? null : row.Output,
                row.InputReported, row.OutputReported))).ToArray();
    }
}
