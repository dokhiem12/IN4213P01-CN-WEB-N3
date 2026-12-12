using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;
using StudentLabor.Application.Features.Activities;
using StudentLabor.Application.Features.Registrations;
using StudentLabor.Domain;

namespace StudentLabor.Application.Features.AI;

public interface IAiDiagnostics
{
    void Tool(Guid requestId, string name, string status);
    void Recommendation(Guid requestId, string status) { }
}

internal sealed record ToolCard(string Kind, object Data);
internal sealed record ToolResponse(object Data, ToolCard? Card = null, PendingAction? Pending = null,
    IReadOnlyList<KnowledgeHit>? Sources = null);

public sealed class AiToolDispatcher(ActivityService activities, RegistrationService registrations,
    AiActions actions, KnowledgeService knowledge)
{
    internal Task<OpenActivityCounts> CountOpenAsync(CancellationToken ct) => activities.CountOpenAsync(ct);

    internal async Task<ToolResponse> SearchPoliciesAsync(string question, string query, Guid requestId, CancellationToken ct)
    {
        var sources = await knowledge.SearchAsync(question, requestId, ct);
        if (sources.Count == 0 && !string.Equals(question, query, StringComparison.Ordinal))
            sources = await knowledge.SearchAsync(query, requestId, ct);
        return new(sources.Select(x => new
        {
            id = x.Citation.ChunkId,
            x.Citation.Title,
            x.Citation.Section,
            x.Citation.IsDemo,
            x.Content
        }).ToArray(), Sources: sources);
    }

    internal static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() }
    };

    internal static readonly AiTool[] Definitions =
    [
        new("GetAvailableActivities", "Tìm đợt đã công bố, chưa bắt đầu và còn chỗ. Tìm trước khi đề xuất đăng ký.",
            """{"type":"object","additionalProperties":false,"properties":{"from":{"type":"string","format":"date"},"to":{"type":"string","format":"date"},"keyword":{"type":"string","maxLength":100}}}"""),
        new("GetActivityDetails", "Tra cứu chi tiết đợt theo ID thực đã thấy.",
            """{"type":"object","additionalProperties":false,"properties":{"activityId":{"type":"string","format":"uuid"}},"required":["activityId"]}"""),
        new("GetRemainingSlots", "Tra số chỗ hiện tại theo ID đợt thực đã thấy.",
            """{"type":"object","additionalProperties":false,"properties":{"activityId":{"type":"string","format":"uuid"}},"required":["activityId"]}"""),
        new("GetMyRegistrations", "Tra lịch sử của sinh viên đang đăng nhập.",
            """{"type":"object","additionalProperties":false,"properties":{"from":{"type":"string","format":"date"},"to":{"type":"string","format":"date"},"status":{"type":"string","enum":["Registered","Completed","Absent","Cancelled"]}}}"""),
        new("GetMyLaborTotals", "Chỉ tra tiến độ cá nhân của sinh viên đang đăng nhập: buổi đã công nhận, số buổi còn thiếu theo mốc DEMO (có tính mức giảm nếu được duyệt) và trạng thái giấy xác nhận hoàn thành. Dùng SearchLaborPolicies cho câu hỏi về quy định chung.",
            """{"type":"object","additionalProperties":false,"properties":{}}"""),
        new("RegisterActivity", "Đề xuất thao tác chờ xác nhận. Chỉ dùng khi người dùng yêu cầu đăng ký và đã xác định đúng một đợt; công cụ chưa ghi đăng ký.",
            """{"type":"object","additionalProperties":false,"properties":{"activityId":{"type":"string","format":"uuid"}},"required":["activityId"]}"""),
        new("SearchLaborPolicies", "Tìm hướng dẫn DEMO hiện tại và thiết kế mở rộng về đăng ký, trùng lịch, hủy, điểm danh, nghiệm thu khu vực, xử lý khi mưa, giảm lao động, công nhận và giấy xác nhận hoàn thành.",
            """{"type":"object","additionalProperties":false,"properties":{"query":{"type":"string","maxLength":400}},"required":["query"]}""")
    ];

    internal async Task<ToolResponse> ExecuteAsync(AiCall call, Guid userId, Guid conversationId, Guid requestId, string question,
        CancellationToken ct)
    {
        if (!Definitions.Any(x => x.Name == call.Name))
            throw new AppException("AI_TOOL_NOT_ALLOWED", "Công cụ không được phép.", 400);
        if (call.Arguments.Length > 1600) throw Invalid();
        using var json = JsonDocument.Parse(call.Arguments, new JsonDocumentOptions { MaxDepth = 4 });
        var args = new ToolArguments(json.RootElement);
        switch (call.Name)
        {
            case "GetAvailableActivities":
                {
                    args.Allow("from", "to", "keyword");
                    var (from, to) = args.Dates();
                    var page = await registrations.AvailableActivitiesAsync(userId, new(args.Read("keyword", 100), From: from, To: to), ct);
                    var data = new { items = page.Items.Take(10).Select(Summary).ToArray(), hasMore = page.HasMore || page.Items.Count > 10 };
                    return new(data, new("activities", data));
                }
            case "GetActivityDetails":
            case "GetRemainingSlots":
                {
                    args.Allow("activityId");
                    var details = await registrations.GetDetailsAsync(userId, args.ActivityId(), ct);
                    var summary = Summary(details);
                    return new(summary, new("activity", summary));
                }
            case "GetMyRegistrations":
                {
                    args.Allow("from", "to", "status");
                    var (from, to) = args.Dates();
                    var statusText = args.Read("status", 12);
                    var status = statusText switch
                    {
                        null => (RegistrationStatus?)null,
                        "Registered" => RegistrationStatus.Registered,
                        "Completed" => RegistrationStatus.Completed,
                        "Absent" => RegistrationStatus.Absent,
                        "Cancelled" => RegistrationStatus.Cancelled,
                        _ => throw Invalid()
                    };
                    var page = await registrations.MyHistoryAsync(userId, status, 1, from, to, ct);
                    var data = new
                    {
                        items = page.Items.Take(10).Select(x => new
                        {
                            x.ActivityId,
                            x.Title,
                            x.StartAt,
                            x.EndAt,
                            x.Status,
                            x.IsAssigned,
                            x.CanCancel,
                            x.CancellationDeadline,
                            x.CancelledAt,
                            x.ActivityCancellationReason,
                            x.RemovalReason,
                            x.RecognizedSessions
                        }).ToArray(),
                        hasMore = page.HasMore || page.Items.Count > 10
                    };
                    return new(data, new("registrations", data));
                }
            case "GetMyLaborTotals":
                {
                    args.Allow();
                    // The evidence reference of a reduction stays out of provider context (data minimization).
                    var progress = (await registrations.MyProgressAsync(userId, ct)) with { Reduction = null };
                    return new(progress, new("laborTotals", progress));
                }
            case "RegisterActivity":
                {
                    args.Allow("activityId");
                    var action = await actions.PrepareAsync(userId, conversationId, args.ActivityId(), ct);
                    return new(new { state = "AwaitingUserConfirmation", activityId = action.ActivityId }, Pending: action);
                }
            case "SearchLaborPolicies":
                {
                    args.Allow("query");
                    var query = args.Read("query", 400) ?? throw Invalid();
                    return await SearchPoliciesAsync(question, query, requestId, ct);
                }
            default:
                throw new InvalidOperationException("The allowlist and dispatch cases must agree.");
        }
    }

    private static object Summary(ActivityDto x) => new
    {
        x.Id,
        x.Title,
        x.StartAt,
        x.EndAt,
        x.RegistrationDeadline,
        x.Location,
        x.CreditSessions,
        x.Capacity,
        x.RegisteredCount,
        x.RemainingSlots,
        x.Status,
        x.Phase,
        x.SelfCancellationDeadline,
        x.CanRegisterByActivityState,
        x.RegistrationBlockCode,
        x.ObservedAt
    };

    private static AppException Invalid() => new("AI_TOOL_ARGUMENTS_INVALID", "Tham số công cụ không hợp lệ.", 400);

    private sealed class ToolArguments
    {
        private readonly Dictionary<string, JsonElement> values = new(StringComparer.Ordinal);

        public ToolArguments(JsonElement root)
        {
            if (root.ValueKind != JsonValueKind.Object) throw Invalid();
            foreach (var property in root.EnumerateObject())
                if (!values.TryAdd(property.Name, property.Value)) throw Invalid();
        }

        public void Allow(params string[] keys)
        {
            if (values.Keys.Any(key => !keys.Contains(key, StringComparer.Ordinal))) throw Invalid();
        }

        public string? Read(string key, int max)
        {
            if (!values.TryGetValue(key, out var value)) return null;
            if (value.ValueKind != JsonValueKind.String || value.GetString() is not { } text ||
                string.IsNullOrWhiteSpace(text) || text.Length > max) throw Invalid();
            return text.Trim();
        }

        public Guid ActivityId() => Guid.TryParseExact(Read("activityId", 36), "D", out var id) && id != Guid.Empty
            ? id : throw Invalid();

        public (DateOnly?, DateOnly?) Dates()
        {
            var from = Date("from");
            var to = Date("to");
            if (from > to || from.HasValue && to.HasValue && to.Value.DayNumber - from.Value.DayNumber > 30)
                throw Invalid();
            return (from, to);
        }

        private DateOnly? Date(string key)
        {
            var text = Read(key, 10);
            if (text is null) return null;
            return DateOnly.TryParseExact(text, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date)
                && date.Year is >= 2000 and <= 2099 ? date : throw Invalid();
        }
    }
}
