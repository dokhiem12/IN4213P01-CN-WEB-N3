using StudentLabor.Application;
using StudentLabor.Application.Features.Registrations;
using StudentLabor.Domain;
using Xunit;
namespace StudentLabor.Tests;

public sealed class BusinessTests
{
    [Theory]
    [InlineData(7, 10, 9, 11, true)]
    [InlineData(7, 10, 10, 12, false)]
    [InlineData(10, 12, 7, 10, false)]
    [InlineData(7, 10, 7, 10, true)]
    public void T10_HalfOpenWindows(int start, int end, int otherStart, int otherEnd, bool expected)
    {
        var date = new DateTimeOffset(2030, 1, 1, 0, 0, 0, TimeSpan.Zero);
        Assert.Equal(expected, LaborActivity.Overlaps(date.AddHours(start), date.AddHours(end),
            date.AddHours(otherStart), date.AddHours(otherEnd)));
    }
    [Theory]
    [InlineData(ActivityStatus.Open, 5, 3, -1, "ACTIVITY_STARTED")]
    [InlineData(ActivityStatus.Open, 5, 5, 1, "ACTIVITY_FULL")]
    [InlineData(ActivityStatus.Closed, 5, 0, 1, "REGISTRATION_CLOSED")]
    [InlineData(ActivityStatus.Open, 5, 3, 1, null)]
    public void T09_RegistrationState(ActivityStatus status, int capacity, int count, int startOffset, string? code)
    {
        var now = DateTimeOffset.UtcNow;
        Assert.Equal(code, RegistrationRules.ActivityBlock(status, now.AddHours(startOffset), capacity, count, now));
    }
    [Fact]
    public void VietnamDateFilterUsesLocalDay()
    {
        var (from, to) = VietnamTime.Filter(new DateOnly(2030, 1, 1), new DateOnly(2030, 1, 1));
        Assert.Equal(new DateTimeOffset(2029, 12, 31, 17, 0, 0, TimeSpan.Zero), from);
        Assert.Equal(from!.Value.AddDays(1), to);
    }
}
