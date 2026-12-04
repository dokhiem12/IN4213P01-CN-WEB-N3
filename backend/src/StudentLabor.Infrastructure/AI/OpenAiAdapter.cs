using System.ClientModel;
using System.ClientModel.Primitives;
using System.Diagnostics;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using OpenAI;
using OpenAI.Chat;
using OpenAI.Embeddings;
using StudentLabor.Application;
using StudentLabor.Application.Features.AI;
namespace StudentLabor.Infrastructure.AI;

public sealed class OpenAiOptions
{
    public string ApiKey { get; set; } = "";
    public string Endpoint { get; set; } = "https://api.openai.com/v1";
    public string? EmbeddingEndpoint { get; set; }
    public string? EmbeddingApiKey { get; set; }
    public string? ModerationEndpoint { get; set; }
    public string? ModerationApiKey { get; set; }
    public string ChatModel { get; set; } = "";
    public string EmbeddingModel { get; set; } = "";
    public string ModerationModel { get; set; } = "";
    public string CloudflareTranslationModel { get; set; } = "";
    public int EmbeddingDimensions { get; set; } = 1536;
    public int MaxOutputTokens { get; set; } = 800;
    public bool UseJsonResponseFormat { get; set; } = true;
    public bool RequireInitialToolCall { get; set; }
    public bool CloudflareDisableThinking { get; set; }

    public bool IsConfigured =>
        new[] { KeyFor("chat"), KeyFor("embedding"), KeyFor("moderation"), ChatModel, EmbeddingModel, ModerationModel }
            .All(value => !string.IsNullOrWhiteSpace(value)) &&
        (!CloudflareModerationClient.IsEndpoint(EndpointFor("moderation")) || !string.IsNullOrWhiteSpace(CloudflareTranslationModel));

    public Uri EndpointUri(string? endpoint = null)
    {
        if (!Uri.TryCreate(endpoint ?? Endpoint, UriKind.Absolute, out var uri) ||
            uri.Scheme != Uri.UriSchemeHttps && !(uri.Scheme == Uri.UriSchemeHttp && uri.IsLoopback) ||
            uri.UserInfo.Length > 0 || uri.Query.Length > 0 || uri.Fragment.Length > 0)
            throw new InvalidOperationException("OpenAI:Endpoint must be HTTPS or loopback HTTP, without credentials, query or fragment.");
        return uri;
    }

    public string KeyFor(string operation) => operation switch
    {
        "embedding" => EmbeddingApiKey ?? (EmbeddingEndpoint is null ? ApiKey : ""),
        "moderation" => ModerationApiKey ?? (ModerationEndpoint is null ? ApiKey : ""),
        _ => ApiKey
    };

    public Uri EndpointFor(string operation) => EndpointUri(operation switch
    {
        "embedding" => EmbeddingEndpoint,
        "moderation" => ModerationEndpoint,
        _ => null
    });
}

public static class OpenAiErrors
{
    public static bool IsQuotaExhausted(string? response)
    {
        if (string.IsNullOrWhiteSpace(response) || response.Length > 16384) return false;
        try
        {
            using var json = JsonDocument.Parse(response);
            if (json.RootElement.ValueKind != JsonValueKind.Object ||
                !json.RootElement.TryGetProperty("error", out var error) || error.ValueKind != JsonValueKind.Object)
                return false;
            return IsQuotaField(error, "code") || IsQuotaField(error, "type");
        }
        catch (JsonException) { return false; }
    }

    private static bool IsQuotaField(JsonElement error, string name) =>
        error.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String &&
        value.GetString() is "credit_balance_exhausted" or "insufficient_quota";
}

public sealed class OpenAiAdapter(IOptions<OpenAiOptions> options, ILogger<OpenAiAdapter> log, AiUsageWriter usage,
    GeminiModerationClient geminiModeration, CloudflareModerationClient cloudflareModeration) : IAiProvider, IAiDiagnostics
{
    public void Recommendation(Guid requestId, string status) =>
        log.LogInformation("AI recommendations {RequestId} {Status}", requestId, status);

    private OpenAIClient Client(string operation)
    {
        var key = options.Value.KeyFor(operation);
        if (string.IsNullOrWhiteSpace(key))
            throw new AppException("AI_NOT_CONFIGURED", "Trợ lý AI chưa được cấu hình.", 503);
        return new OpenAIClient(new ApiKeyCredential(key), new OpenAIClientOptions
        {
            Endpoint = options.Value.EndpointFor(operation),
            NetworkTimeout = TimeSpan.FromSeconds(30),
            RetryPolicy = new ClientRetryPolicy(maxRetries: 0)
        });
    }
    public Task<AiReply> ChatAsync(IReadOnlyList<AiMessage> messages, IReadOnlyList<AiTool> tools,
        Guid requestId, CancellationToken ct) => ChatCoreAsync(messages, tools, requestId, null, ct);

    public Task<AiReply> StreamChatAsync(IReadOnlyList<AiMessage> messages, IReadOnlyList<AiTool> tools,
        Guid requestId, Func<CancellationToken, Task> onUpdate, CancellationToken ct) =>
        ChatCoreAsync(messages, tools, requestId, onUpdate, ct);

    private Task<AiReply> ChatCoreAsync(IReadOnlyList<AiMessage> messages, IReadOnlyList<AiTool> tools,
        Guid requestId, Func<CancellationToken, Task>? onUpdate, CancellationToken ct) =>
        RunAsync("chat", options.Value.ChatModel, requestId, async () =>
    {
        var converted = new List<ChatMessage>();
        foreach (var message in messages)
        {
            converted.Add(message.Role switch
            {
                "system" => new SystemChatMessage(message.Text),
                "user" => new UserChatMessage(message.Text),
                "tool" => new ToolChatMessage(message.CallId, message.Text),
                "assistant" when message.Calls?.Count > 0 => new AssistantChatMessage(
                    message.Calls.Select(x => ChatToolCall.CreateFunctionToolCall(x.Id, x.Name, BinaryData.FromString(x.Arguments)))),
                "assistant" => new AssistantChatMessage(message.Text),
                _ => throw new InvalidOperationException("Unsupported server message role.")
            });
        }
        var config = new ChatCompletionOptions
        {
            MaxOutputTokenCount = options.Value.MaxOutputTokens,
            ToolChoice = options.Value.RequireInitialToolCall && tools.Count > 0 && !messages.Any(x => x.Role == "tool")
                ? ChatToolChoice.CreateRequiredChoice() : null,
            ResponseFormat = tools.Count == 0 && options.Value.UseJsonResponseFormat ? ChatResponseFormat.CreateJsonObjectFormat() : null
        };
        if (options.Value.CloudflareDisableThinking && options.Value.EndpointFor("chat").Host == "api.cloudflare.com")
        {
#pragma warning disable SCME0001 // Provider-specific request property.
            config.Patch.Set("$.chat_template_kwargs.enable_thinking"u8, false);
#pragma warning restore SCME0001
        }
        foreach (var tool in tools)
            config.Tools.Add(ChatTool.CreateFunctionTool(tool.Name, tool.Description, BinaryData.FromString(tool.Parameters)));
        var client = Client("chat").GetChatClient(options.Value.ChatModel);
        if (onUpdate is not null)
            return await ReadStreamAsync(client, converted, config, onUpdate, ct);

        var completion = (await client.CompleteChatAsync(converted, config, ct)).Value;
        log.LogInformation("AI usage {RequestId} {Model} input={Input} output={Output}", requestId,
            options.Value.ChatModel, completion.Usage?.InputTokenCount, completion.Usage?.OutputTokenCount);
        var reply = new AiReply(string.Concat(completion.Content.Select(x => x.Text)),
            completion.ToolCalls.Select(x => new AiCall(x.Id, x.FunctionName, x.FunctionArguments.ToString())).ToArray());
        return new ProviderResult<AiReply>(reply, completion.Usage?.InputTokenCount, completion.Usage?.OutputTokenCount);
    }, ct);

    private static async Task<ProviderResult<AiReply>> ReadStreamAsync(ChatClient client, IReadOnlyList<ChatMessage> messages,
        ChatCompletionOptions config, Func<CancellationToken, Task> onUpdate, CancellationToken ct)
    {
        var text = new StringBuilder();
        var calls = new SortedDictionary<int, StreamToolCall>();
        ChatTokenUsage? tokens = null;
        ChatFinishReason? finish = null;
        long? lastUpdate = null;
        await foreach (var update in client.CompleteChatStreamingAsync(messages, config, ct).WithCancellation(ct))
        {
            foreach (var part in update.ContentUpdate)
                text.Append(part.Text);
            foreach (var tool in update.ToolCallUpdates)
            {
                if (!calls.TryGetValue(tool.Index, out var call))
                {
                    if (calls.Count >= 8)
                        throw new AppException("AI_TOOL_LIMIT", "Trợ lý yêu cầu quá nhiều công cụ. Vui lòng thử lại.", 503);
                    calls.Add(tool.Index, call = new());
                }
                call.Id ??= tool.ToolCallId;
                call.Name ??= tool.FunctionName;
                call.Arguments.Append(tool.FunctionArgumentsUpdate?.ToString());
                if (call.Arguments.Length > 1600)
                    throw new AppException("AI_TOOL_ARGUMENTS_INVALID", "Tham số công cụ không hợp lệ.", 422);
            }
            if (text.Length > 32_000)
                throw new AppException("AI_RESPONSE_TOO_LONG", "Phản hồi của trợ lý vượt giới hạn.", 503);

            tokens = update.Usage ?? tokens;
            finish = update.FinishReason ?? finish;
            if ((update.ContentUpdate.Count > 0 || update.ToolCallUpdates.Count > 0) &&
                (lastUpdate is null || Stopwatch.GetElapsedTime(lastUpdate.Value).TotalMilliseconds >= 250))
            {
                lastUpdate = Stopwatch.GetTimestamp();
                await onUpdate(ct);
            }
        }
        if (finish is not (ChatFinishReason.Stop or ChatFinishReason.ToolCalls) ||
            (finish == ChatFinishReason.ToolCalls) != (calls.Count > 0) ||
            calls.Values.Any(x => string.IsNullOrWhiteSpace(x.Id) || string.IsNullOrWhiteSpace(x.Name)))
            throw new AppException("AI_STREAM_INCOMPLETE", "Luồng phản hồi của trợ lý kết thúc chưa đầy đủ. Vui lòng thử lại.", 503);

        return new(new AiReply(text.ToString(),
            calls.Values.Select(x => new AiCall(x.Id!, x.Name!, x.Arguments.ToString())).ToArray()),
            tokens?.InputTokenCount, tokens?.OutputTokenCount);
    }

    private sealed class StreamToolCall
    {
        public string? Id { get; set; }
        public string? Name { get; set; }
        public StringBuilder Arguments { get; } = new();
    }
    public async Task<bool> FlaggedAsync(string text, Guid requestId, CancellationToken ct)
    {
        var endpoint = options.Value.EndpointFor("moderation");
        var key = options.Value.KeyFor("moderation");
        var model = options.Value.ModerationModel;
        if (CloudflareModerationClient.IsEndpoint(endpoint))
        {
            var translationModel = options.Value.CloudflareTranslationModel;
            var translation = await RunAsync("moderation", translationModel, requestId, async () =>
            {
                var reply = await cloudflareModeration.TranslateAsync(endpoint, key, translationModel, text, ct);
                return new ProviderResult<string>(reply.Text, reply.InputTokens, reply.OutputTokens);
            }, ct);
            if (await ClassifyCloudflareAsync(translation))
                return true;
            return !string.Equals(translation.Trim(), text.Trim(), StringComparison.Ordinal) &&
                await ClassifyCloudflareAsync(text);
        }

        return await RunAsync("moderation", model, requestId, async () =>
        {
            if (endpoint == GeminiModerationClient.Endpoint)
            {
                var decision = await geminiModeration.ClassifyAsync(key, model, text, ct);
                return new ProviderResult<bool>(decision.Flagged, decision.InputTokens, decision.OutputTokens);
            }

            var response = await Client("moderation").GetModerationClient(model).ClassifyTextAsync(text, ct);
            return new ProviderResult<bool>(response.Value.Flagged);
        }, ct);

        Task<bool> ClassifyCloudflareAsync(string content) => RunAsync("moderation", model, requestId, async () =>
        {
            var decision = await cloudflareModeration.ClassifyAsync(endpoint, key, model, content, ct);
            return new ProviderResult<bool>(decision.Flagged, decision.InputTokens, decision.OutputTokens);
        }, ct);
    }
    public Task<float[]> EmbedAsync(string text, Guid requestId, CancellationToken ct) =>
        RunAsync("embedding", options.Value.EmbeddingModel, requestId, async () =>
        {
            var result = (await Client("embedding").GetEmbeddingClient(options.Value.EmbeddingModel).GenerateEmbeddingsAsync(
                new[] { text }, new EmbeddingGenerationOptions { Dimensions = options.Value.EmbeddingDimensions }, ct)).Value;
            return new ProviderResult<float[]>(result[0].ToFloats().ToArray(), result.Usage?.InputTokenCount);
        }, ct);

    private sealed record ProviderResult<T>(T Value, int? Input = null, int? Output = null);
    private async Task<T> RunAsync<T>(string operation, string model, Guid requestId, Func<Task<ProviderResult<T>>> action, CancellationToken ct)
    {
        var stopwatch = Stopwatch.StartNew();
        var entry = new AiUsage { RequestId = requestId, Model = model, Operation = operation,
            Status = "error", CreatedAt = DateTimeOffset.UtcNow };
        try
        {
            var result = await action();
            entry.Status = "ok";
            entry.InputTokens = result.Input;
            entry.OutputTokens = result.Output;
            log.LogInformation("AI {RequestId} {Operation} {Model} ok {LatencyMs}", requestId, operation, model, stopwatch.ElapsedMilliseconds);
            return result.Value;
        }
        catch (ClientResultException error)
        {
            var quotaExhausted = error.Status == 429 && OpenAiErrors.IsQuotaExhausted(error.GetRawResponse()?.Content?.ToString());
            throw ProviderError(error.Status, quotaExhausted);
        }
        catch (HttpRequestException error) when (error.StatusCode is { } status)
        {
            throw ProviderError((int)status, quotaExhausted: false);
        }
        catch (HttpRequestException)
        {
            throw new AppException("AI_PROVIDER_UNAVAILABLE", "Không thể kết nối dịch vụ AI. Vui lòng thử lại sau.", 503);
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
            entry.Status = "timeout";
            throw new AppException("AI_TIMEOUT", "Dịch vụ AI phản hồi quá lâu. Vui lòng thử lại.", 503);
        }
        catch (OperationCanceledException)
        {
            entry.Status = "cancelled";
            throw;
        }
        finally
        {
            entry.LatencyMs = stopwatch.ElapsedMilliseconds;
            await usage.WriteAsync(entry);
        }

        AppException ProviderError(int status, bool quotaExhausted)
        {
            entry.Status = quotaExhausted ? "quota_exhausted" : "http_" + status;
            log.LogWarning("AI {RequestId} {Operation} {Model} HTTP {Status} {LatencyMs}",
                requestId, operation, model, status, stopwatch.ElapsedMilliseconds);
            if (quotaExhausted)
                return new("AI_QUOTA_EXHAUSTED", "Dịch vụ AI đã hết credits hoặc quota. Vui lòng kiểm tra số dư API của provider.", 503);
            if (status == 429)
                return new("AI_RATE_LIMITED", "Provider AI đang giới hạn lượt gọi. Vui lòng thử lại sau.", 503);
            return new("AI_PROVIDER_UNAVAILABLE", operation switch
            {
                "moderation" => "Dịch vụ kiểm duyệt AI chưa khả dụng. Vui lòng kiểm tra cấu hình provider.",
                "embedding" => "Dịch vụ embedding chưa khả dụng. Vui lòng kiểm tra cấu hình provider.",
                _ => "Dịch vụ AI đang gặp sự cố. Vui lòng thử lại sau."
            }, 503);
        }
    }
    public void Tool(Guid requestId, string name, string status) =>
        log.LogInformation("AI tool {RequestId} {Tool} {Status}", requestId, name, status);
}
