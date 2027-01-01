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
/// <summary>Data goes to the model, Card to the UI; Summary is a backend-written sentence used when the model text cannot be verified.</summary>
internal sealed record ToolResponse(object Data, ToolCard? Card = null, PendingAction? Pending = null,
    IReadOnlyList<KnowledgeHit>? Sources = null, string? Summary = null);

public sealed class AiToolDispatcher(ActivityService activities, RegistrationService registrations,
    AiActions actions, KnowledgeService knowledge)
{
    private const int MaxSources = 8;

    internal Task<OpenActivityCounts> CountOpenAsync(CancellationToken ct) => activities.CountOpenAsync(ct);

    internal async Task<ToolResponse> SearchPoliciesAsync(string question, string query, Guid requestId, CancellationToken ct)
    {
        var sources = await knowledge.SearchAsync(question, requestId, ct);
        // A follow-up such as "thế đi muộn thì sao?" is only understandable through the query the model rewrote.
        if (!string.Equals(question, query, StringComparison.OrdinalIgnoreCase))
            sources = sources.Concat(await knowledge.SearchAsync(query, requestId, ct))
                .GroupBy(hit => hit.Citation.ChunkId).Select(hits => hits.MinBy(hit => hit.CosineDistance)!)
                .OrderBy(hit => hit.CosineDistance).Take(MaxSources).ToArray();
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
        new("GetAvailableActivities", "Tìm các đợt sinh viên này có thể đăng ký: đã công bố, chưa bắt đầu, còn chỗ. Dùng cho câu hỏi về đợt sắp tới, đợt cuối tuần, đợt theo địa điểm hoặc tên. Chỉ truyền keyword khi người dùng nêu tên đợt hoặc địa điểm cụ thể, không truyền từ chung như \"lao động\". Tìm trước khi đề xuất đăng ký.",
            """{"type":"object","additionalProperties":false,"properties":{"from":{"type":"string","format":"date","description":"Ngày đầu, yyyy-MM-dd"},"to":{"type":"string","format":"date","description":"Ngày cuối, cách from tối đa 30 ngày. Bỏ trống nếu không có ngày cuối."},"keyword":{"type":"string","maxLength":100}}}"""),
        new("GetActivityDetails", "Tra cứu chi tiết một đợt theo ID thực đã thấy: mô tả công việc, loại việc, mức độ nặng nhẹ, giới tính, khoa, lớp được tham gia, hạn đăng ký, tiêu chí hoàn thành và lý do chưa đăng ký được.",
            """{"type":"object","additionalProperties":false,"properties":{"activityId":{"type":"string","format":"uuid"}},"required":["activityId"]}"""),
        new("GetRemainingSlots", "Tra số chỗ hiện tại theo ID đợt thực đã thấy.",
            """{"type":"object","additionalProperties":false,"properties":{"activityId":{"type":"string","format":"uuid"}},"required":["activityId"]}"""),
        new("GetMyRegistrations", "Tra lịch đã đăng ký và lịch sử của sinh viên đang đăng nhập. Hỏi lịch sắp tới thì truyền status Registered và from là ngày hôm nay, rồi chỉ nêu lượt có timing là Sắp diễn ra. Kết quả gồm điểm danh, đi muộn, khu vực, số buổi được công nhận, vắng, đã hủy và lý do.",
            """{"type":"object","additionalProperties":false,"properties":{"from":{"type":"string","format":"date","description":"Ngày đầu, yyyy-MM-dd"},"to":{"type":"string","format":"date","description":"Ngày cuối, cách from tối đa 30 ngày. Bỏ trống nếu không có ngày cuối."},"status":{"type":"string","enum":["Registered","Completed","Absent","Cancelled"]}}}"""),
        new("GetMyLaborTotals", "Chỉ tra tiến độ cá nhân của sinh viên đang đăng nhập: buổi đã công nhận, số buổi còn thiếu theo mốc DEMO (có tính mức giảm nếu được duyệt) và trạng thái giấy xác nhận hoàn thành. Dùng SearchLaborPolicies cho câu hỏi về quy định chung.",
            """{"type":"object","additionalProperties":false,"properties":{}}"""),
        new("RegisterActivity", "Tạo thẻ chờ xác nhận khi người dùng yêu cầu đăng ký và đã xác định đúng một đợt, kể cả khi họ nói \"đợt đó\" về đợt vừa nhắc (lấy ID từ dữ liệu đã xác minh của lượt trước). Công cụ chưa ghi đăng ký.",
            """{"type":"object","additionalProperties":false,"properties":{"activityId":{"type":"string","format":"uuid"}},"required":["activityId"]}"""),
        new("SearchLaborPolicies", "Tìm hướng dẫn DEMO về quy trình và cách dùng hệ thống, không dùng khi người dùng nhờ đăng ký một đợt cụ thể. Chủ đề: đăng ký, trùng lịch, hủy, quét QR điểm danh, đi muộn, vắng, mưa, đăng ký theo lớp, lớp phó, giới tính và việc nặng, công nhận buổi, phiếu điều chỉnh, giảm lao động, giấy xác nhận, thông báo nhắc lịch, góp ý, gợi ý đợt, tài khoản, quên hoặc đổi mật khẩu, vị trí các trang.",
            """{"type":"object","additionalProperties":false,"properties":{"query":{"type":"string","maxLength":400}},"required":["query"]}""")
    ];

    internal async Task<ToolResponse> ExecuteAsync(AiCall call, Guid userId, Guid conversationId, Guid requestId, string question,
        DateTimeOffset now, CancellationToken ct)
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
                    var items = page.Items.Take(10).ToArray();
                    var hasMore = page.HasMore || page.Items.Count > 10;
                    var card = new { items = items.Select(Summary).ToArray(), hasMore };
                    return new(new { count = items.Length, items = items.Select(x => Facts(x, 200)).ToArray(), hasMore },
                        new("activities", card), Summary: items.Length == 0
                            ? "Hiện không có đợt nào phù hợp mà bạn có thể đăng ký."
                            : $"Có {(hasMore ? "hơn " : "")}{items.Length} đợt bạn có thể đăng ký:");
                }
            case "GetActivityDetails":
            case "GetRemainingSlots":
                {
                    args.Allow("activityId");
                    var details = await registrations.GetDetailsAsync(userId, args.ActivityId(), ct);
                    return new(Facts(details, 800), new("activity", Summary(details)), Summary: DescribeActivity(details));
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
                    var items = page.Items.Take(10).ToArray();
                    var hasMore = page.HasMore || page.Items.Count > 10;
                    var card = new
                    {
                        items = items.Select(x => new
                        {
                            x.ActivityId,
                            x.Title,
                            StartAt = Local(x.StartAt),
                            EndAt = Local(x.EndAt),
                            x.Status,
                            x.IsAssigned,
                            x.CanCancel,
                            CancellationDeadline = Local(x.CancellationDeadline),
                            CancelledAt = Local(x.CancelledAt),
                            x.ActivityCancellationReason,
                            x.RemovalReason,
                            x.RecognizedSessions
                        }).ToArray(),
                        hasMore
                    };
                    var data = new { count = items.Length, items = items.Select(x => RegistrationFacts(x, now)).ToArray(), hasMore };
                    return new(data, new("registrations", card), Summary: items.Length == 0
                        ? "Bạn chưa có lượt đăng ký nào phù hợp với nội dung cần tra."
                        : $"Bạn có {(hasMore ? "hơn " : "")}{items.Length} lượt đăng ký phù hợp:");
                }
            case "GetMyLaborTotals":
                {
                    args.Allow();
                    // The evidence reference of a reduction stays out of provider context (data minimization).
                    var progress = (await registrations.MyProgressAsync(userId, ct)) with { Reduction = null };
                    return new(ProgressFacts(progress), new("laborTotals", progress), Summary: DescribeProgress(progress));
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
        StartAt = Local(x.StartAt),
        EndAt = Local(x.EndAt),
        RegistrationDeadline = Local(x.RegistrationDeadline),
        x.Location,
        x.CreditSessions,
        x.Capacity,
        x.RegisteredCount,
        x.RemainingSlots,
        x.Status,
        x.Phase,
        SelfCancellationDeadline = Local(x.SelfCancellationDeadline),
        x.CanRegisterByActivityState,
        x.RegistrationBlockCode,
        ObservedAt = Local(x.ObservedAt)
    };

    private static object Facts(ActivityDto x, int descriptionLength) => new
    {
        x.Id,
        x.Title,
        startAt = Text(x.StartAt),
        endAt = Text(x.EndAt),
        registrationDeadline = Text(x.RegistrationDeadline),
        selfCancellationDeadline = Text(x.SelfCancellationDeadline),
        x.Location,
        description = Shorten(x.Description, descriptionLength),
        workCategory = x.WorkCategory == WorkCategory.EventSupport ? "Phục vụ sự kiện" : "Vệ sinh khuôn viên, phòng ban",
        workIntensity = x.WorkIntensity switch
        {
            WorkIntensity.Light => "Việc nhẹ",
            WorkIntensity.Heavy => "Việc nặng",
            _ => "Có cả việc nhẹ và việc nặng"
        },
        genderEligibility = x.GenderEligibility switch
        {
            GenderEligibility.MaleOnly => "Chỉ sinh viên nam",
            GenderEligibility.FemaleOnly => "Chỉ sinh viên nữ",
            _ => "Cả nam và nữ"
        },
        eligibleFaculty = x.EligibleFaculty ?? "Mọi khoa",
        eligibleClass = x.EligibleClassName ?? "Mọi lớp",
        priorityClass = x.PriorityClassName,
        priorityUntil = Text(x.PriorityUntil),
        enrollment = x.EnrollmentMode switch
        {
            EnrollmentMode.Assigned => "Cán bộ gán danh sách",
            EnrollmentMode.Mixed => "Sinh viên tự đăng ký hoặc cán bộ gán danh sách",
            _ => "Sinh viên tự đăng ký"
        },
        completionCriteria = Shorten(x.CompletionCriteria, 300),
        x.CreditSessions,
        x.Capacity,
        x.RegisteredCount,
        x.RemainingSlots,
        phase = PhaseText(x.Phase),
        canRegister = x.RegistrationBlockCode is null && x.CanRegisterByActivityState,
        cannotRegisterReason = x.RegistrationBlockCode is { } code ? RegistrationRules.Error(code).Message : null,
        cancellationReason = Shorten(x.CancellationReason, 300)
    };

    private static object RegistrationFacts(HistoryItem x, DateTimeOffset now) => new
    {
        x.ActivityId,
        x.Title,
        x.Location,
        startAt = Text(x.StartAt),
        endAt = Text(x.EndAt),
        status = x.Status switch
        {
            RegistrationStatus.Registered => "Đã đăng ký, chưa có kết quả",
            RegistrationStatus.Completed => "Đã có kết quả",
            RegistrationStatus.Absent => "Vắng",
            _ => "Đã hủy"
        },
        // The model is unreliable at comparing dates, so "upcoming" is decided here.
        timing = now < x.StartAt ? "Sắp diễn ra" : now < x.EndAt ? "Đang trong giờ diễn ra" : "Đã qua",
        x.IsAssigned,
        x.CanCancel,
        cancellationDeadline = Text(x.CancellationDeadline),
        cancelledAt = Text(x.CancelledAt),
        x.ActivityCancellationReason,
        x.RemovalReason,
        x.WorkArea,
        x.IsAreaLeader,
        checkedInAt = Text(x.CheckedInAt),
        checkedOutAt = Text(x.CheckedOutAt),
        x.IsLate,
        x.CreditSessions,
        recognizedSessions = Plain(x.RecognizedSessions)
    };

    private static object ProgressFacts(LaborProgress x) => new
    {
        totalRecognizedSessions = Plain(x.TotalRecognizedSessions),
        x.CompletedCount,
        x.RequiredSessions,
        remainingSessions = Plain(x.RemainingSessions),
        x.IsReduced,
        x.IsDemo,
        certificateStatus = StatusText(x.Status),
        certificateIssuedAt = Text(x.Certificate?.IssuedAt),
        certificatePickupFrom = Text(x.Certificate?.PickupFrom),
        certificateCollectedAt = Text(x.Certificate?.CollectedAt)
    };

    private static string DescribeActivity(ActivityDto x) => x.RegistrationBlockCode is { } code
        ? $"Đợt “{x.Title}” còn {x.RemainingSlots} trên {x.Capacity} chỗ. {RegistrationRules.Error(code).Message}"
        : $"Đợt “{x.Title}” bắt đầu lúc {Text(x.StartAt)}, còn {x.RemainingSlots} trên {x.Capacity} chỗ.";

    private static string DescribeProgress(LaborProgress x)
    {
        var total = $"Bạn đã được công nhận {Number(x.TotalRecognizedSessions)} buổi";
        if (x.RequiredSessions is not { } required || x.RemainingSessions is not { } remaining)
            return total + ". Hệ thống chưa cấu hình mốc số buổi cần đạt.";
        return total + (remaining > 0
            ? $", còn thiếu {Number(remaining)} buổi so với mốc DEMO {required} buổi."
            : $", đạt mốc DEMO {required} buổi. Giấy xác nhận: {StatusText(x.Status).ToLowerInvariant()}.");
    }

    private static string StatusText(CompletionStatus status) => status switch
    {
        CompletionStatus.InProgress => "Chưa đủ buổi",
        CompletionStatus.AwaitingCertificate => "Đủ buổi, chờ cấp giấy xác nhận",
        CompletionStatus.ReadyForPickup => "Đã cấp giấy, chờ nhận",
        CompletionStatus.Collected => "Đã nhận giấy xác nhận",
        _ => "Chưa cấu hình mốc số buổi"
    };

    private static string PhaseText(ActivityPhase phase) => phase switch
    {
        ActivityPhase.Open => "Mở đăng ký",
        ActivityPhase.RosterLocked => "Chốt danh sách",
        ActivityPhase.InProgress => "Đang diễn ra",
        ActivityPhase.AwaitingResults => "Chờ xử lý kết quả",
        ActivityPhase.Completed => "Hoàn thành",
        ActivityPhase.Cancelled => "Đã hủy",
        _ => "Nháp"
    };

    private static readonly string[] Weekdays =
        ["Chủ nhật", "Thứ Hai", "Thứ Ba", "Thứ Tư", "Thứ Năm", "Thứ Sáu", "Thứ Bảy"];

    private static DateTimeOffset? Local(DateTimeOffset? value) => value?.ToOffset(VietnamTime.Offset);
    private static DateTimeOffset Local(DateTimeOffset value) => value.ToOffset(VietnamTime.Offset);

    /// <summary>Vietnam time in words, so the model never converts time zones itself.</summary>
    private static string? Text(DateTimeOffset? value)
    {
        if (Local(value) is not { } local) return null;
        return $"{local.ToString("HH:mm", CultureInfo.InvariantCulture)} {Weekdays[(int)local.DayOfWeek]} {local.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture)}";
    }

    /// <summary>Drops trailing zeros so the model says "15 buổi", not "15.00 buổi".</summary>
    private static decimal? Plain(decimal? value) => value is { } number
        ? decimal.Parse(number.ToString("0.##", CultureInfo.InvariantCulture), CultureInfo.InvariantCulture) : null;

    private static string Number(decimal value) => value.ToString("0.##", CultureInfo.InvariantCulture).Replace('.', ',');

    private static string? Shorten(string? text, int max)
    {
        if (string.IsNullOrWhiteSpace(text)) return null;
        text = AiTextSafety.Redact(text.Trim());
        return text.Length <= max ? text : text[..(char.IsHighSurrogate(text[max - 1]) ? max - 1 : max)] + "…";
    }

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
            // The model reads this message and retries; a generic error made it repeat the same arguments.
            if (from > to || from.HasValue && to.HasValue && to.Value.DayNumber - from.Value.DayNumber > 30)
                throw new AppException("AI_TOOL_ARGUMENTS_INVALID",
                    "Ngày to phải từ ngày from trở đi và cách from tối đa 30 ngày. Gọi lại và bỏ trống to nếu người dùng không nêu ngày cuối.", 400);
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
