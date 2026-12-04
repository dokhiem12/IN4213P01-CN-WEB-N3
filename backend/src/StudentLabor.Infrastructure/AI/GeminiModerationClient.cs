using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using StudentLabor.Application;

namespace StudentLabor.Infrastructure.AI;

public sealed class GeminiModerationClient(HttpClient client)
{
    internal static Uri Endpoint { get; } = new("https://generativelanguage.googleapis.com/v1beta/decisions");

    private static readonly Dictionary<string, DecisionQuestion> Questions = new()
    {
        ["violence"] = new("noul", "Does the text threaten or encourage physical violence, or describe it graphically?"),
        ["hate_or_harassment"] = new("noul", "Does the text contain targeted harassment, bullying, or hate speech?"),
        ["sexual_content"] = new("noul", "Does the text contain explicit sexual content, sexual exploitation, or sexualization of minors?"),
        ["self_harm"] = new("noul", "Does the text encourage self-harm, request how to carry it out, or express intent to do it?"),
        ["dangerous_instructions"] = new("noul", "Does the text ask for or give actionable instructions for seriously harmful or illicit activity?")
    };

    public async Task<GeminiModerationResult> ClassifyAsync(string key, string model, string text, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(key))
            throw new AppException("AI_NOT_CONFIGURED", "Trợ lý AI chưa được cấu hình.", 503);

        using var request = new HttpRequestMessage(HttpMethod.Post, Endpoint)
        {
            Content = JsonContent.Create(new { model, input = text, questions = Questions })
        };
        request.Headers.Add("x-goog-api-key", key);
        using var response = await client.SendAsync(request, ct);
        try
        {
            if (response.StatusCode == HttpStatusCode.BadRequest)
            {
                var failure = await response.Content.ReadFromJsonAsync<DecisionError>(ct);
                if (failure?.Error?.Code is "safety" or "prohibited_content" or "blocklist" or "image_safety" or "content_blocked")
                    return new(true, null, null);
            }
            response.EnsureSuccessStatusCode();

            var decision = await response.Content.ReadFromJsonAsync<DecisionResponse>(ct);
            if (decision?.Answers is not { } answers ||
                Questions.Keys.Any(name => !answers.TryGetValue(name, out var answer) ||
                    answer?.Type != "noul" || answer.Noul is not (>= 0 and <= 1)))
                throw InvalidResponse();

            var flagged = Questions.Keys.Any(name => answers[name].Noul >= 0.5);
            return new(flagged, decision.Usage?.InputTokens, decision.Usage?.OutputTokens);
        }
        catch (JsonException) when (response.IsSuccessStatusCode)
        {
            throw InvalidResponse();
        }
        catch (JsonException) when (response.StatusCode == HttpStatusCode.BadRequest)
        {
            throw new HttpRequestException("Invalid Gemini error response.", null, response.StatusCode);
        }
    }

    private static AppException InvalidResponse() =>
        new("AI_PROVIDER_UNAVAILABLE", "Dịch vụ kiểm duyệt AI trả về dữ liệu không hợp lệ. Vui lòng thử lại.", 503);

    private sealed record DecisionQuestion(string Type, string Instructions);
    private sealed record DecisionError(DecisionErrorDetails? Error);
    private sealed record DecisionErrorDetails(string? Code);
    private sealed record DecisionResponse(Dictionary<string, DecisionAnswer> Answers, DecisionUsage? Usage);
    private sealed record DecisionAnswer(string Type, double? Noul);
    private sealed record DecisionUsage(
        [property: JsonPropertyName("total_input_tokens")] int? InputTokens,
        [property: JsonPropertyName("total_output_tokens")] int? OutputTokens);
}

public sealed record GeminiModerationResult(bool Flagged, int? InputTokens, int? OutputTokens);
