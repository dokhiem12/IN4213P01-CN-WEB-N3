using StudentLabor.Infrastructure.AI;
using Xunit;
namespace StudentLabor.Tests;

public sealed class OpenAiErrorsTests
{
    [Theory]
    [InlineData("""{"error":{"code":"credit_balance_exhausted","type":"insufficient_quota"}}""",true)]
    [InlineData("""{"error":{"code":null,"type":"insufficient_quota"}}""",true)]
    [InlineData("""{"error":{"code":"rate_limit_exceeded","type":"rate_limit_error"}}""",false)]
    [InlineData("""{"error":{"code":{"nested":"insufficient_quota"}}}""",false)]
    [InlineData("""{"error":null}""",false)]
    [InlineData("invalid-json",false)]
    [InlineData("[]",false)]
    [InlineData(null,false)]
    public void DistinguishesCreditsFromTemporaryRateLimit(string? response, bool expected) =>
        Assert.Equal(expected, OpenAiErrors.IsQuotaExhausted(response));
}
