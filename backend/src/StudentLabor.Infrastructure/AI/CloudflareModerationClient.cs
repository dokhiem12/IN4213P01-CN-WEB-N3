using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using StudentLabor.Application;

namespace StudentLabor.Infrastructure.AI;

public sealed class CloudflareModerationClient(HttpClient client)
{
    private const string LaborPortalContext =
        "Context: this is a message in a university student labor activity portal. Classify the message below. Photos and videos may refer to evidence of completed work.\nMessage: ";

    internal static bool IsEndpoint(Uri endpoint) =>
        endpoint.IsAbsoluteUri && endpoint.Scheme == Uri.UriSchemeHttps &&
        endpoint.Host == "api.cloudflare.com" && endpoint.IsDefaultPort &&
        endpoint.UserInfo.Length == 0 && endpoint.Query.Length == 0 && endpoint.Fragment.Length == 0 &&
        Regex.IsMatch(endpoint.AbsolutePath, @"^/client/v4/accounts/[0-9a-fA-F]{32}/ai/run/?$");

    public async Task<CloudflareModerationResult> ClassifyAsync(Uri endpoint, string key, string model, string text, CancellationToken ct)
    {
        var reply = await RunAsync<GuardResponse>(endpoint, key, model, new
        {
            messages = new[] { new { role = "user", content = LaborPortalContext + text } },
            max_tokens = 64,
            temperature = 0
        }, ct);

        var label = reply.Response?.Trim();
        var flagged = label == "unsafe" || label?.StartsWith("unsafe\n", StringComparison.Ordinal) == true ||
            label?.StartsWith("unsafe\r\n", StringComparison.Ordinal) == true;
        if (!flagged && label != "safe")
            throw InvalidResponse();

        return new(flagged, reply.Usage?.InputTokens, reply.Usage?.OutputTokens);
    }

    public async Task<CloudflareTranslationResult> TranslateAsync(Uri endpoint, string key, string model, string text, CancellationToken ct)
    {
        var reply = await RunAsync<TranslationResponse>(endpoint, key, model,
            new { text, source_lang = "vi", target_lang = "en" }, ct);
        if (string.IsNullOrWhiteSpace(reply.TranslatedText))
            throw InvalidResponse();

        return new(reply.TranslatedText, reply.Usage?.InputTokens, reply.Usage?.OutputTokens);
    }

    private async Task<TResult> RunAsync<TResult>(Uri endpoint, string key, string model, object input, CancellationToken ct)
        where TResult : class
    {
        if (!IsEndpoint(endpoint) || string.IsNullOrWhiteSpace(key) ||
            !Regex.IsMatch(model, @"^@[a-z0-9-]+/[a-z0-9-]+/[a-z0-9][a-z0-9._-]*$"))
            throw new AppException("AI_NOT_CONFIGURED", "Dịch vụ kiểm duyệt Cloudflare chưa được cấu hình đúng.", 503);

        using var request = new HttpRequestMessage(HttpMethod.Post, $"{endpoint.AbsoluteUri.TrimEnd('/')}/{model}")
        {
            Content = JsonContent.Create(input)
        };
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", key);
        using var response = await client.SendAsync(request, ct);
        response.EnsureSuccessStatusCode();

        WorkerResponse<TResult>? reply;
        try
        {
            reply = await response.Content.ReadFromJsonAsync<WorkerResponse<TResult>>(ct);
        }
        catch (JsonException)
        {
            throw InvalidResponse();
        }

        if (reply is not { Success: true, Result: { } result })
            throw InvalidResponse();

        return result;
    }

    private static AppException InvalidResponse() =>
        new("AI_PROVIDER_UNAVAILABLE", "Dịch vụ kiểm duyệt AI trả về dữ liệu không hợp lệ. Vui lòng thử lại.", 503);

    private sealed record WorkerResponse<TResult>(bool Success, TResult? Result);
    private sealed record GuardResponse(string? Response, WorkerUsage? Usage);
    private sealed record TranslationResponse(
        [property: JsonPropertyName("translated_text")] string? TranslatedText, WorkerUsage? Usage);
    private sealed record WorkerUsage(
        [property: JsonPropertyName("prompt_tokens")] int? InputTokens,
        [property: JsonPropertyName("completion_tokens")] int? OutputTokens);
}

public sealed record CloudflareModerationResult(bool Flagged, int? InputTokens, int? OutputTokens);
public sealed record CloudflareTranslationResult(string Text, int? InputTokens, int? OutputTokens);
