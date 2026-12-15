using System.Text.Json;
using StudentLabor.Application;
using StudentLabor.Application.Features.Activities;
using StudentLabor.Application.Features.AI;
using StudentLabor.Application.Features.Recommendations;
using StudentLabor.Domain;
using Xunit;

namespace StudentLabor.Tests.Unit;

public sealed class RecommendationTests
{
    private readonly ApplicationScenario scenario = new();
    private readonly CandidatePort candidates = new();
    private RecommendationService Service => new(candidates, scenario.Registrations, scenario.Identity,
        scenario.Provider, scenario.Diagnostics, scenario.Settings, scenario.Clock);
    private Guid User => scenario.Store.Student.UserId;
    private ActivityDto Activity => ActivityService.Describe(scenario.Store.Activity, 0, scenario.Clock.GetUtcNow());
    private RecommendationInput Input => new(Activity.StartAt, Activity.EndAt, "Cây xanh DEMO");

    public RecommendationTests() => candidates.Items = [Activity];

    [Fact]
    public async Task EmptyCandidatesDoNotCallAnyProvider()
    {
        candidates.Items = [];
        var result = await Service.RecommendAsync(User, Input, default);
        Assert.Equal("Empty", result.Mode);
        Assert.Empty(result.Recommendations);
        Assert.Empty(scenario.Provider.Requests);
        Assert.Equal(0, scenario.Provider.Moderations);
    }

    [Theory]
    [InlineData("from")]
    [InlineData("to")]
    [InlineData("range")]
    [InlineData("preference")]
    public async Task InvalidInputDoesNotReadCandidatesOrCallAi(string field)
    {
        var input = field switch
        {
            "from" => Input with { AvailableFrom = scenario.Clock.GetUtcNow() },
            "to" => Input with { AvailableTo = Input.AvailableFrom },
            "range" => Input with { AvailableTo = Input.AvailableFrom!.Value.AddDays(91) },
            _ => Input with { Preference = new string('a', 501) }
        };
        var error = await Assert.ThrowsAsync<AppException>(() => Service.RecommendAsync(User, input, default));
        Assert.Equal(400, error.Status);
        Assert.Equal(0, candidates.Calls);
        Assert.Empty(scenario.Provider.Requests);
    }

    [Fact]
    public async Task StudentIdentityComesFromAuthenticatedUser()
    {
        var error = await Assert.ThrowsAsync<AppException>(() => Service.RecommendAsync(Guid.NewGuid(), Input, default));
        Assert.Equal(403, error.Status);
        Assert.Equal(0, candidates.Calls);
    }

    [Fact]
    public async Task ValidRankingReturnsOnlyServerFactsAndNeverRegisters()
    {
        scenario.Provider.Replies.Enqueue(Reply(Row(Activity.Id, RecommendationService.Reason(Activity))));
        var result = await Service.RecommendAsync(User, Input, default);
        Assert.Equal("Ai", result.Mode);
        Assert.Equal(Activity.Id, Assert.Single(result.Recommendations).Activity.Id);
        Assert.Equal(scenario.Store.Student.Id, candidates.StudentId);
        Assert.Equal(2, scenario.Provider.Moderations);
        Assert.Empty(Assert.Single(scenario.Provider.Requests).Tools);
        Assert.Empty(scenario.Store.Actions);
        Assert.Empty(scenario.Store.Registrations);
        Assert.Empty(scenario.Store.Results);
    }

    [Fact]
    public async Task ModelRankingCanReorderCandidatesButCannotReplaceTheirFacts()
    {
        var later = new LaborActivity { Title = "Chăm sóc cây xanh DEMO", Description = "Cây xanh DEMO", Location = "Khu B DEMO",
            StartAt = Activity.EndAt, EndAt = Activity.EndAt.AddHours(1), CreditSessions = 1, Capacity = 2, Status = ActivityStatus.Open };
        scenario.Store.ExtraActivities.Add(later);
        var described = ActivityService.Describe(later, 0, scenario.Clock.GetUtcNow());
        candidates.Items = [Activity, described];
        scenario.Provider.Replies.Enqueue(Reply(Row(later.Id, RecommendationService.Reason(described)), Row(Activity.Id, RecommendationService.Reason(Activity))));
        var result = await Service.RecommendAsync(User, Input with { AvailableTo = later.EndAt }, default);
        Assert.Equal("Ai", result.Mode);
        Assert.Equal(new[] { later.Id, Activity.Id }, result.Recommendations.Select(x => x.Activity.Id));
        Assert.Equal(later.Title, result.Recommendations[0].Activity.Title);
        Assert.Equal(1, result.Recommendations[0].Activity.CreditSessions);
    }

    [Fact]
    public async Task InvalidIdsDuplicatesAndInventedReasonsAreDiscarded()
    {
        var good = Row(Activity.Id, RecommendationService.Reason(Activity));
        scenario.Provider.Replies.Enqueue(Reply(Row(Guid.NewGuid(), "Đã đăng ký"),
            Row(Activity.Id, "Tự động công nhận 999 giờ"), good, good));
        var result = await Service.RecommendAsync(User, Input, default);
        Assert.Equal("Ai", result.Mode);
        Assert.Single(result.Recommendations);
        Assert.Equal(3, scenario.Diagnostics.RecommendationStatuses.Count(x => x == "discarded_item"));
        Assert.Empty(scenario.Store.Registrations);
    }

    [Theory]
    [InlineData("not json")]
    [InlineData("{\"recommendations\":{}}")]
    [InlineData("{\"recommendations\":[],\"registered\":true}")]
    [InlineData("{\"recommendations\":[{\"activityId\":5,\"reason\":null}]}")]
    [InlineData("{\"recommendations\":[{\"activityId\":\"foreign-id\",\"reason\":\"wrong\"}]}")]
    public async Task T32_MalformedOutputUsesClearlyLabeledBasicList(string text)
    {
        scenario.Provider.Replies.Enqueue(new(text, []));
        var result = await Service.RecommendAsync(User, Input, default);
        Assert.Equal("Basic", result.Mode);
        Assert.Equal("AI_INVALID_RESPONSE", result.FallbackCode);
        Assert.Single(result.Recommendations);
        Assert.Contains("không phải", result.Message);
        Assert.Single(scenario.Provider.Requests); // No unbounded repair loop.
        Assert.Empty(scenario.Store.Registrations);
    }

    [Fact]
    public async Task ToolCallsNeverExecute()
    {
        scenario.Provider.Replies.Enqueue(new("", [new("untrusted", "RegisterActivity", "{}")]));
        var result = await Service.RecommendAsync(User, Input, default);
        Assert.Equal("Basic", result.Mode);
        Assert.Empty(scenario.Store.Actions);
        Assert.Empty(scenario.Store.Registrations);
    }

    [Fact]
    public async Task MissingConfigurationReturnsBasicWithoutProviderCalls()
    {
        scenario.Settings = scenario.Settings with { Configured = false };
        var result = await Service.RecommendAsync(User, Input, default);
        Assert.Equal("AI_NOT_CONFIGURED", result.FallbackCode);
        Assert.Single(result.Recommendations);
        Assert.Empty(scenario.Provider.Requests);
        Assert.Equal(0, scenario.Provider.Moderations);
    }

    [Theory]
    [InlineData("AI_QUOTA_EXHAUSTED")]
    [InlineData("AI_RATE_LIMITED")]
    [InlineData("AI_PROVIDER_UNAVAILABLE")]
    public async Task ProviderFailureKeepsBasicSearchAvailable(string code)
    {
        scenario.Provider.OnChat = () => throw new AppException(code, "Provider unavailable", 503);
        var result = await Service.RecommendAsync(User, Input, default);
        Assert.Equal(code, result.FallbackCode);
        Assert.Equal("Basic", result.Mode);
        Assert.Single(result.Recommendations);
    }

    [Fact]
    public async Task FallbackAlsoRefreshesEligibilityAndExplainsAnEmptyResult()
    {
        scenario.Provider.OnChat = () =>
        {
            scenario.Store.Activity.Status = ActivityStatus.Closed;
            throw new AppException("AI_RATE_LIMITED", "Temporary provider failure", 503);
        };
        var result = await Service.RecommendAsync(User, Input, default);
        Assert.Equal("Empty", result.Mode);
        Assert.Equal("AI_RATE_LIMITED", result.FallbackCode);
        Assert.Empty(result.Recommendations);
        Assert.Contains("Không có đợt", result.Message);
    }

    [Fact]
    public async Task TimeoutFallsBackButRequestCancellationPropagates()
    {
        scenario.Provider.Timeout = true;
        var result = await Service.RecommendAsync(User, Input, default);
        Assert.Equal("AI_TIMEOUT", result.FallbackCode);
        Assert.Single(result.Recommendations);
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => Service.RecommendAsync(User, Input, cancellation.Token));
    }

    [Fact]
    public async Task BlockedInputDoesNotCallChatOrCreateRegistration()
    {
        scenario.Provider.BlockInput = true;
        var error = await Assert.ThrowsAsync<AppException>(() => Service.RecommendAsync(User, Input, default));
        Assert.Equal("AI_CONTENT_BLOCKED", error.Code);
        Assert.Empty(scenario.Provider.Requests);
        Assert.Empty(scenario.Store.Registrations);
    }

    [Fact]
    public async Task BlockedOutputIsReplacedByDeterministicBasicFacts()
    {
        scenario.Provider.BlockAt = 2;
        scenario.Provider.Replies.Enqueue(Reply(Row(Activity.Id, RecommendationService.Reason(Activity))));
        var result = await Service.RecommendAsync(User, Input, default);
        Assert.Equal("Basic", result.Mode);
        Assert.Equal("AI_CONTENT_BLOCKED", result.FallbackCode);
    }

    [Theory]
    [InlineData("closed")]
    [InlineData("full")]
    [InlineData("conflict")]
    [InlineData("duplicate")]
    [InlineData("started")]
    [InlineData("outside")]
    public async Task EligibilityIsRecheckedAfterModelResponds(string change)
    {
        var reply = Reply(Row(Activity.Id, RecommendationService.Reason(Activity)));
        scenario.Provider.OnChat = () =>
        {
            switch (change)
            {
                case "closed": scenario.Store.Activity.Status = ActivityStatus.Closed; break;
                case "full": scenario.Store.Activity.Capacity = 0; break;
                case "conflict": scenario.Store.Conflict = true; break;
                case "duplicate": scenario.Store.Registrations.Add(new() { ActivityId = Activity.Id, StudentId = scenario.Store.Student.Id }); break;
                case "started": scenario.Clock.Now = Activity.StartAt; break;
                default: scenario.Store.Activity.EndAt = Activity.EndAt.AddHours(1); break;
            }
            return reply;
        };
        var result = await Service.RecommendAsync(User, Input, default);
        Assert.Empty(result.Recommendations);
        Assert.Equal("Empty", result.Mode);
        Assert.Empty(scenario.Store.Actions);
    }

    [Fact]
    public async Task PromptOmitsStudentProfileAndRedactsPreferenceSecrets()
    {
        await Service.RecommendAsync(User, Input with { Preference = "Cây xanh demo@example.com sk-1234567890abcdefghijk" }, default);
        var messages = Assert.Single(scenario.Provider.Requests).Messages;
        var text = string.Join('\n', messages.Select(x => x.Text));
        Assert.DoesNotContain("demo@example.com", text);
        Assert.DoesNotContain("sk-1234567890abcdefghijk", text);
        Assert.DoesNotContain(scenario.Store.Student.StudentCode, text);
        Assert.DoesNotContain(User.ToString(), text);
        Assert.Contains("[đã ẩn]", messages[1].Text is { } json ? JsonDocument.Parse(json).RootElement.GetProperty("preference").GetString() : "");
    }

    private static object Row(Guid id, string reason) => new { activityId = id, reason };
    private static AiReply Reply(params object[] rows) => new(JsonSerializer.Serialize(new { recommendations = rows }), []);
    private sealed class CandidatePort : IRecommendationRepository
    {
        public IReadOnlyList<ActivityDto> Items { get; set; } = [];
        public int Calls { get; private set; }
        public Guid StudentId { get; private set; }
        public Task<IReadOnlyList<ActivityDto>> CandidatesAsync(Guid studentId, DateTimeOffset from,
            DateTimeOffset to, DateTimeOffset now, int limit, CancellationToken ct)
        { Calls++; StudentId = studentId; return Task.FromResult(Items); }
    }
}
