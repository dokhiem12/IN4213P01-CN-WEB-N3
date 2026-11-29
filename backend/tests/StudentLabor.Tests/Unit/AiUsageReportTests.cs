using StudentLabor.Application;
using StudentLabor.Application.Features.AI;
using Xunit;

namespace StudentLabor.Tests.Unit;

public sealed class AiUsageReportTests
{
    private readonly UsageReader reader = new();
    private readonly ControlledClock clock = new();
    private AiUsageReportService Service => new(reader, clock);

    [Fact]
    public async Task DefaultSevenDayRangeUsesVietnamDayAndInclusiveEnd()
    {
        clock.Now = new(2030, 1, 1, 20, 0, 0, TimeSpan.Zero); // Jan 2 in Vietnam.
        var report = await Service.GetAsync(null, null, default);
        Assert.Equal(new DateOnly(2029, 12, 27), report.From);
        Assert.Equal(new DateOnly(2030, 1, 2), report.To);
        Assert.Equal(new DateTimeOffset(2029, 12, 26, 17, 0, 0, TimeSpan.Zero), reader.From);
        Assert.Equal(new DateTimeOffset(2030, 1, 2, 17, 0, 0, TimeSpan.Zero), reader.To);
        Assert.Equal(clock.Now, report.ObservedAt);
    }

    [Theory]
    [InlineData(2030, 2, 2, 2030, 2, 1)]
    [InlineData(1999, 12, 31, 2000, 1, 1)]
    [InlineData(2099, 12, 31, 2100, 1, 1)]
    [InlineData(2030, 1, 1, 2031, 1, 2)]
    public async Task InvalidRangeIsRejectedBeforeReading(int fy, int fm, int fd, int ty, int tm, int td)
    {
        var error = await Assert.ThrowsAsync<AppException>(() => Service.GetAsync(new(fy, fm, fd), new(ty, tm, td), default));
        Assert.Equal(400, error.Status);
        Assert.Equal(0, reader.Calls);
    }

    [Theory]
    [InlineData(1, 1, 1)]
    [InlineData(9999, 12, 31)]
    public async Task OutOfRangeEndWithDefaultStartProducesValidationError(int y, int m, int d)
    {
        var error = await Assert.ThrowsAsync<AppException>(() => Service.GetAsync(null, new(y, m, d), default));
        Assert.Equal(400, error.Status);
        Assert.Equal(0, reader.Calls);
    }

    [Fact]
    public async Task EarliestSupportedEndAndMaximumRangeAreAccepted()
    {
        var minimum = await Service.GetAsync(null, new(2000, 1, 1), default);
        Assert.Equal(minimum.To, minimum.From);
        var maximum = await Service.GetAsync(new(2030, 1, 1), new(2031, 1, 1), default);
        Assert.Equal(365, maximum.To.DayNumber - maximum.From.DayNumber);
    }

    [Fact]
    public async Task EmptyReportHasZeroRequestsAndNoInventedTokenMetadata()
    {
        var report = await Service.GetAsync(null, null, default);
        Assert.Equal(0, report.Totals.RequestCount);
        Assert.Equal(0, report.Totals.SuccessfulRequests);
        Assert.Equal(0, report.Totals.FailedRequests);
        Assert.Null(report.Totals.InputTokens);
        Assert.Null(report.Totals.OutputTokens);
        Assert.Empty(report.Groups);
    }

    [Fact]
    public async Task KnownTokenSubtotalsPreserveCoverageAcrossIndependentOperations()
    {
        reader.Groups = [new("chat", "test-chat", new(3, 2, 1, 4294967294, 12, 2, 1)),
            new("embedding", "test-embedding", new(1, 1, 0, 40, null, 1, 0)),
            new("moderation", "test-moderation", new(2, 1, 1, null, null, 0, 0))];
        var report = await Service.GetAsync(null, null, default);
        Assert.Equal(6, report.Totals.RequestCount);
        Assert.Equal(4, report.Totals.SuccessfulRequests);
        Assert.Equal(2, report.Totals.FailedRequests);
        Assert.Equal(4294967334L, report.Totals.InputTokens);
        Assert.Equal(12, report.Totals.OutputTokens);
        Assert.Equal(3, report.Totals.InputReportedRequests);
        Assert.Equal(1, report.Totals.OutputReportedRequests);
    }

    [Fact]
    public async Task ReportedZeroRemainsDifferentFromMissingUsage()
    {
        reader.Groups = [new("chat", "test-chat", new(1, 1, 0, 0, null, 1, 0))];
        var report = await Service.GetAsync(null, null, default);
        Assert.Equal(0, report.Totals.InputTokens);
        Assert.Null(report.Totals.OutputTokens);
        Assert.Equal(1, report.Totals.InputReportedRequests);
    }

    [Fact]
    public async Task CancelledRequestDoesNotReadReport()
    {
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => Service.GetAsync(null, null, cancellation.Token));
        Assert.Equal(0, reader.Calls);
    }

    private sealed class UsageReader : IAiUsageReader
    {
        public IReadOnlyList<AiUsageGroup> Groups { get; set; } = [];
        public int Calls { get; private set; }
        public DateTimeOffset From { get; private set; }
        public DateTimeOffset To { get; private set; }
        public Task<IReadOnlyList<AiUsageGroup>> ReadAsync(DateTimeOffset fromInclusive, DateTimeOffset toExclusive, CancellationToken ct)
        { Calls++; From = fromInclusive; To = toExclusive; return Task.FromResult(Groups); }
    }
}
