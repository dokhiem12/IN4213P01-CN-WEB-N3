using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Xunit;

namespace StudentLabor.Tests;

[Trait("Category", "Postgres")]
public sealed class ChatStreamHttpTests(ApiTestFixture fixture) : IClassFixture<ApiTestFixture>
{
    [Fact]
    public async Task CountQuestionUsesDatabaseEvenWhenChatProviderIsUnavailable()
    {
        var student = await fixture.LoginAsync("sinhvien1");
        using var client = fixture.Factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", student.AccessToken);
        var route = await NewConversationAsync(client);
        fixture.Database.Ai.Reset();
        fixture.Database.Ai.FailChat = true;

        using var response = await client.PostAsJsonAsync(route[..^"/stream".Length],
            new { message = "hiện có bao nhiêu đợt lao động còn mở" });
        response.EnsureSuccessStatusCode();
        var turn = await response.Content.ReadFromJsonAsync<JsonElement>();
        var answer = turn.GetProperty("answer").GetString();
        Assert.Contains("5 đợt lao động đang mở đăng ký, trong đó có 4 đợt còn chỗ", answer);
        Assert.Contains("tra trực tiếp từ hệ thống", answer);
        Assert.Equal(0, fixture.Database.Ai.ChatCalls);
        Assert.Equal(2, fixture.Database.Ai.ModerationCalls);
        Assert.Equal(JsonValueKind.Null, turn.GetProperty("pendingAction").ValueKind);
    }

    [Fact]
    public async Task ProgressUsesEachStudentsOwnRecognizedSessionsAndStreamsVerifiedResult()
    {
        var studentA = await fixture.LoginAsync("sinhvien1");
        var studentB = await fixture.LoginAsync("demo.student.b");
        using var clientA = fixture.Factory.CreateClient();
        using var clientB = fixture.Factory.CreateClient();
        clientA.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", studentA.AccessToken);
        clientB.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", studentB.AccessToken);
        var routeA = await NewConversationAsync(clientA);
        var routeB = await NewConversationAsync(clientB);

        fixture.Database.Ai.Reset();
        using var forbidden = await clientB.PostAsJsonAsync(routeA, new { message = "Tiến độ lao động của tôi?" });
        Assert.Equal(HttpStatusCode.NotFound, forbidden.StatusCode);
        Assert.Equal(0, fixture.Database.Ai.ChatCalls);

        foreach (var (client, route, recognized) in new[] { (clientA, routeA, 3), (clientB, routeB, 0) })
        {
            fixture.Database.Ai.Replies.Enqueue(new("", [new("progress", "GetMyLaborTotals", "{}")]));
            fixture.Database.Ai.Replies.Enqueue(new(JsonSerializer.Serialize(new
            {
                answer = $"Bạn đã có {recognized} buổi và còn thiếu {18 - recognized} buổi so với mốc DEMO.",
                citationChunkIds = Array.Empty<Guid>()
            }), []));
            using var response = await client.PostAsJsonAsync(route, new { message = "Tôi còn thiếu bao nhiêu buổi?" });
            response.EnsureSuccessStatusCode();
            Assert.Equal("text/event-stream", response.Content.Headers.ContentType?.MediaType);
            var events = await response.Content.ReadAsStringAsync();
            var frames = events.Split("\n\n", StringSplitOptions.RemoveEmptyEntries);
            Assert.StartsWith("event: processing\n", frames[0]);
            var parts = frames.Where(frame => frame.StartsWith("event: answer\n")).Select(ReadData).ToArray();
            Assert.True(parts.Length > 1);
            Assert.StartsWith("event: complete\n", frames[^1]);
            var turn = ReadData(frames[^1]);
            Assert.Equal(turn.GetProperty("answer").GetString(), string.Concat(parts.Select(part => part.GetProperty("text").GetString())));

            var cards = JsonSerializer.Deserialize<JsonElement>(turn.GetProperty("cardsJson").GetString()!);
            var progress = cards[0].GetProperty("data");
            Assert.Equal(recognized, progress.GetProperty("totalRecognizedSessions").GetDecimal());
            Assert.Equal(18, progress.GetProperty("requiredSessions").GetInt32());
            Assert.Equal(18 - recognized, progress.GetProperty("remainingSessions").GetDecimal());
            Assert.True(progress.GetProperty("isDemo").GetBoolean());
            var history = await client.GetFromJsonAsync<JsonElement>(route[..^"/stream".Length]);
            Assert.Equal(turn.GetProperty("messageId").GetGuid(), history.GetProperty("items")[0].GetProperty("messageId").GetGuid());
        }
    }

    [Fact]
    public async Task FailedModerationAfterStreamStartsSendsErrorWithoutAnswerOrCompletion()
    {
        var student = await fixture.LoginAsync("sinhvien1");
        using var client = fixture.Factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", student.AccessToken);
        var route = await NewConversationAsync(client);
        fixture.Database.Ai.Reset();
        fixture.Database.Ai.FailModerationAt = 2;
        using var response = await client.PostAsJsonAsync(route, new { message = "Khi nào có kết quả lao động?" });
        response.EnsureSuccessStatusCode();
        var events = await response.Content.ReadAsStringAsync();
        Assert.Contains("event: processing\n", events);
        Assert.Contains("event: error\n", events);
        Assert.Contains("AI_PROVIDER_UNAVAILABLE", events);
        Assert.DoesNotContain("event: answer\n", events);
        Assert.DoesNotContain("event: complete\n", events);
    }

    private static async Task<string> NewConversationAsync(HttpClient client)
    {
        using var response = await client.PostAsync("/api/ai/conversations", null);
        response.EnsureSuccessStatusCode();
        var conversation = await response.Content.ReadFromJsonAsync<JsonElement>();
        return $"/api/ai/conversations/{conversation.GetProperty("id").GetGuid()}/messages/stream";
    }

    private static JsonElement ReadData(string frame) =>
        JsonSerializer.Deserialize<JsonElement>(frame.Split('\n').Single(line => line.StartsWith("data: "))[6..]);
}
