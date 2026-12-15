namespace StudentLabor.Application.Features.AI;

public sealed record AiUsageMetrics(long RequestCount, long SuccessfulRequests, long FailedRequests,
    long? InputTokens, long? OutputTokens, long InputReportedRequests, long OutputReportedRequests);
public sealed record AiUsageGroup(string Operation, string Model, AiUsageMetrics Metrics);
public sealed record AiUsageReport(DateOnly From, DateOnly To, DateTimeOffset ObservedAt,
    AiUsageMetrics Totals, IReadOnlyList<AiUsageGroup> Groups);

public interface IAiUsageReader
{
    Task<IReadOnlyList<AiUsageGroup>> ReadAsync(DateTimeOffset fromInclusive, DateTimeOffset toExclusive, CancellationToken ct);
}

public sealed class AiUsageReportService(IAiUsageReader reader, TimeProvider clock)
{
    public async Task<AiUsageReport> GetAsync(DateOnly? from, DateOnly? to, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        var observedAt = clock.GetUtcNow();
        var today = DateOnly.FromDateTime(observedAt.ToOffset(VietnamTime.Offset).DateTime);
        var end = to ?? today;
        var (fromUtc, toUtc) = VietnamTime.Filter(from, end);
        var start = from ?? DateOnly.FromDayNumber(Math.Max(new DateOnly(2000, 1, 1).DayNumber, end.DayNumber - 6));
        if (end.DayNumber - start.DayNumber >= 366)
            throw AppException.Invalid(new() { ["to"] = ["Mỗi lần xem thống kê tối đa 366 ngày."] });
        var groups = await reader.ReadAsync(fromUtc ?? VietnamTime.StartOfDay(start), toUtc!.Value, ct);
        var inputReported = groups.Sum(x => x.Metrics.InputReportedRequests);
        var outputReported = groups.Sum(x => x.Metrics.OutputReportedRequests);
        var totals = new AiUsageMetrics(groups.Sum(x => x.Metrics.RequestCount),
            groups.Sum(x => x.Metrics.SuccessfulRequests), groups.Sum(x => x.Metrics.FailedRequests),
            inputReported == 0 ? null : groups.Sum(x => x.Metrics.InputTokens ?? 0),
            outputReported == 0 ? null : groups.Sum(x => x.Metrics.OutputTokens ?? 0), inputReported, outputReported);
        return new(start, end, observedAt, totals, groups);
    }
}
