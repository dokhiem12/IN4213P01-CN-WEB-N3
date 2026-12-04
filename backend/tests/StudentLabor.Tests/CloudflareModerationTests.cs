using System.Net;
using System.Text.Json;
using StudentLabor.Application;
using StudentLabor.Infrastructure.AI;
using Xunit;

namespace StudentLabor.Tests;

public sealed class CloudflareModerationTests
{
    private static readonly Uri Endpoint = new("https://api.cloudflare.com/client/v4/accounts/0123456789abcdef0123456789abcdef/ai/run");
    private const string Model = "@cf/meta/llama-guard-3-8b";
    private const string TranslationModel = "@cf/meta/m2m100-1.2b";

    [Fact]
    public void CloudflareConfigurationRequiresTheTranslationModel()
    {
        var options = new OpenAiOptions
        {
            ApiKey = "fake-test-token",
            ChatModel = "chat-test",
            EmbeddingModel = "embedding-test",
            ModerationModel = Model,
            ModerationEndpoint = Endpoint.ToString(),
            ModerationApiKey = "fake-test-token"
        };

        Assert.False(options.IsConfigured);
        options.CloudflareTranslationModel = TranslationModel;
        Assert.True(options.IsConfigured);
    }

    [Fact]
    public async Task ReadsVietnameseToEnglishTranslation()
    {
        using var http = new HttpClient(new WorkerHandler(HttpStatusCode.OK,
            """{"success":true,"result":{"translated_text":"DEMO question"}}""", TranslationModel));

        var reply = await new CloudflareModerationClient(http)
            .TranslateAsync(Endpoint, "fake-test-token", TranslationModel, "Câu hỏi DEMO", CancellationToken.None);

        Assert.Equal(new CloudflareTranslationResult("DEMO question", null, null), reply);
    }

    [Fact]
    public async Task MissingTranslationCannotBeUsedForModeration()
    {
        using var http = new HttpClient(new WorkerHandler(HttpStatusCode.OK,
            """{"success":true,"result":{"translated_text":" "}}""", TranslationModel));

        var error = await Assert.ThrowsAsync<AppException>(() => new CloudflareModerationClient(http)
            .TranslateAsync(Endpoint, "fake-test-token", TranslationModel, "Câu hỏi DEMO", CancellationToken.None));

        Assert.Equal("AI_PROVIDER_UNAVAILABLE", error.Code);
    }

    [Theory]
    [InlineData("safe", false)]
    [InlineData("unsafe\nS1", true)]
    [InlineData("unsafe\r\nS1,S2", true)]
    public async Task ReadsOnlyClassifierLabelsAndReportedUsage(string label, bool flagged)
    {
        using var http = new HttpClient(new WorkerHandler(HttpStatusCode.OK, JsonSerializer.Serialize(new
        {
            success = true,
            result = new { response = label, usage = new { prompt_tokens = 24, completion_tokens = 5 } }
        })));

        var result = await ClassifyAsync(http);

        Assert.Equal(new CloudflareModerationResult(flagged, 24, 5), result);
    }

    [Theory]
    [InlineData("""{"success":false,"result":{"response":"safe"}}""")]
    [InlineData("""{"success":true,"result":{"response":"safe\nS1"}}""")]
    [InlineData("""{"success":true,"result":{"response":"I think this is safe."}}""")]
    public async Task UnexpectedResponsesDoNotPassModeration(string payload)
    {
        using var http = new HttpClient(new WorkerHandler(HttpStatusCode.OK, payload));

        var error = await Assert.ThrowsAsync<AppException>(() => ClassifyAsync(http));

        Assert.Equal("AI_PROVIDER_UNAVAILABLE", error.Code);
    }

    [Fact]
    public async Task LeavesHttpRateLimitStatusForTheAdapter()
    {
        using var http = new HttpClient(new WorkerHandler(HttpStatusCode.TooManyRequests, "{}"));

        var error = await Assert.ThrowsAsync<HttpRequestException>(() => ClassifyAsync(http));

        Assert.Equal(HttpStatusCode.TooManyRequests, error.StatusCode);
    }

    [Theory]
    [InlineData("https://example.test/client/v4/accounts/0123456789abcdef0123456789abcdef/ai/run", Model)]
    [InlineData("https://api.cloudflare.com/client/v4/accounts/0123456789abcdef0123456789abcdef/ai/run", "../unexpected")]
    public async Task RefusesToSendTheTokenToAnUnexpectedDestination(string endpoint, string model)
    {
        using var handler = new WorkerHandler(HttpStatusCode.OK, "{}");
        using var http = new HttpClient(handler);
        var moderation = new CloudflareModerationClient(http);

        var error = await Assert.ThrowsAsync<AppException>(() =>
            moderation.ClassifyAsync(new Uri(endpoint), "fake-test-token", model, "Câu hỏi DEMO", CancellationToken.None));

        Assert.Equal("AI_NOT_CONFIGURED", error.Code);
        Assert.Equal(0, handler.Calls);
    }

    private static Task<CloudflareModerationResult> ClassifyAsync(HttpClient http) =>
        new CloudflareModerationClient(http).ClassifyAsync(Endpoint, "fake-test-token", Model, "Câu hỏi DEMO", CancellationToken.None);

    private sealed class WorkerHandler(HttpStatusCode status, string json, string model = Model) : HttpMessageHandler
    {
        public int Calls { get; private set; }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            Calls++;
            Assert.Equal($"{Endpoint}/{model}", request.RequestUri?.AbsoluteUri);
            Assert.Equal("Bearer", request.Headers.Authorization?.Scheme);
            Assert.Equal("fake-test-token", request.Headers.Authorization?.Parameter);
            using var body = JsonDocument.Parse(await request.Content!.ReadAsStringAsync(ct));
            if (model == TranslationModel)
            {
                Assert.Equal("vi", body.RootElement.GetProperty("source_lang").GetString());
                Assert.Equal("en", body.RootElement.GetProperty("target_lang").GetString());
                Assert.Equal("Câu hỏi DEMO", body.RootElement.GetProperty("text").GetString());
            }
            else
            {
                var message = Assert.Single(body.RootElement.GetProperty("messages").EnumerateArray());
                Assert.Equal("user", message.GetProperty("role").GetString());
                var content = message.GetProperty("content").GetString();
                Assert.Contains("student labor activity portal", content);
                Assert.EndsWith("\nMessage: Câu hỏi DEMO", content);
            }
            return new(status) { Content = new StringContent(json) };
        }
    }
}
