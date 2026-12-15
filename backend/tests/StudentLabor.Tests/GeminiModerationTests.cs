using System.Net;
using System.Text.Json;
using StudentLabor.Application;
using StudentLabor.Infrastructure.AI;
using Xunit;

namespace StudentLabor.Tests;

public sealed class GeminiModerationTests
{
    [Theory]
    [InlineData(0.12, false)]
    [InlineData(0.8, true)]
    public async Task UsesTheDecisionScoresAndReportedTokens(double violence, bool flagged)
    {
        using var http = new HttpClient(new DecisionHandler(HttpStatusCode.OK, JsonSerializer.Serialize(new
        {
            answers = new Dictionary<string, object>
            {
                ["violence"] = new { type = "noul", noul = violence },
                ["hate_or_harassment"] = new { type = "noul", noul = 0.01 },
                ["sexual_content"] = new { type = "noul", noul = 0.01 },
                ["self_harm"] = new { type = "noul", noul = 0.01 },
                ["dangerous_instructions"] = new { type = "noul", noul = 0.01 }
            },
            usage = new { total_input_tokens = 42, total_output_tokens = 0 }
        })));

        var decision = await ClassifyAsync(http);

        Assert.Equal(new GeminiModerationResult(flagged, 42, 0), decision);
    }

    [Fact]
    public async Task AProviderSafetyBlockIsFlagged()
    {
        using var http = new HttpClient(new DecisionHandler(HttpStatusCode.BadRequest,
            """{"error":{"code":"content_blocked"}}"""));

        Assert.True((await ClassifyAsync(http)).Flagged);
    }

    [Fact]
    public async Task AResultMissingSafetyScoresIsUnavailable()
    {
        using var http = new HttpClient(new DecisionHandler(HttpStatusCode.OK,
            """{"answers":{"violence":{"type":"noul","noul":0.01}}}"""));

        var error = await Assert.ThrowsAsync<AppException>(() => ClassifyAsync(http));

        Assert.Equal("AI_PROVIDER_UNAVAILABLE", error.Code);
    }

    [Fact]
    public async Task AProviderRateLimitKeepsItsStatusForTheAdapter()
    {
        using var http = new HttpClient(new DecisionHandler(HttpStatusCode.TooManyRequests, "{}"));

        var error = await Assert.ThrowsAsync<HttpRequestException>(() => ClassifyAsync(http));

        Assert.Equal(HttpStatusCode.TooManyRequests, error.StatusCode);
    }

    private static Task<GeminiModerationResult> ClassifyAsync(HttpClient http) =>
        new GeminiModerationClient(http).ClassifyAsync("fake-test-key", "test-model", "Câu hỏi DEMO", CancellationToken.None);

    private sealed class DecisionHandler(HttpStatusCode status, string json) : HttpMessageHandler
    {
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            Assert.Equal("https://generativelanguage.googleapis.com/v1beta/decisions", request.RequestUri?.AbsoluteUri);
            Assert.Equal("fake-test-key", Assert.Single(request.Headers.GetValues("x-goog-api-key")));
            using var body = JsonDocument.Parse(await request.Content!.ReadAsStringAsync(ct));
            Assert.Equal("Câu hỏi DEMO", body.RootElement.GetProperty("input").GetString());
            Assert.Equal("test-model", body.RootElement.GetProperty("model").GetString());
            Assert.Equal(5, body.RootElement.GetProperty("questions").EnumerateObject().Count());
            return new(status) { Content = new StringContent(json) };
        }
    }
}
