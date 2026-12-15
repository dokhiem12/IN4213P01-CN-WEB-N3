using StudentLabor.Application;
using StudentLabor.Application.Features.AI;
using StudentLabor.Infrastructure.AI;
using Xunit;

namespace StudentLabor.Tests;

public sealed class AiContextBudgetTests
{
    private static AiSettings Settings(int limit = 32768) => new(true, "test", 3, 5, .45, 5, 30, 4, 4000, limit, 800, 1024);

    [Fact]
    public void VietnameseAndEmojiUseUtf8BytesRatherThanCharacterLength()
    {
        var ascii = AiContextBudget.EstimateInputTokens([new("user", "a")], []);
        Assert.Equal(ascii + 2, AiContextBudget.EstimateInputTokens([new("user", "ệ")], []));
        Assert.Equal(ascii + 3, AiContextBudget.EstimateInputTokens([new("user", "😀")], []));
    }

    [Fact]
    public void ToolSchemasArgumentsAndResultsConsumeTheSameInputBudget()
    {
        var baseline = AiContextBudget.EstimateInputTokens([new("system", "policy"), new("user", "question")], []);
        var messages = new AiMessage[] { new("system", "policy"), new("user", "question"),
            new("assistant", Calls: [new("call-id", "tool", new string('x', 1000))]), new("tool", new string('x', 2000), CallId: "call-id") };
        Assert.True(AiContextBudget.EstimateInputTokens(messages, [new("tool", "description", new string('x', 500))]) > baseline + 3500);
    }

    [Fact]
    public void TrimmingPreservesCurrentQuestionPolicyAndNewestHistoryPairs()
    {
        var current = new AiMessage("user", "current");
        var messages = new List<AiMessage> { new("system", "policy"), new("user", new string('x', 3000)),
            new("assistant", "old"), new("user", "recent"), new("assistant", "recent answer"), current };
        new AiContextBudget(Settings(4096)).TrimHistoryAndValidate(messages, [], current);
        Assert.Equal(new[] { "policy", "recent", "recent answer", "current" }, messages.Select(message => message.Text!).ToArray());
        Assert.Same(current, messages[^1]);
    }

    [Fact]
    public void OversizedCurrentInputIsRejectedWithoutDroppingSystemPolicy()
    {
        var current = new AiMessage("user", new string('x', 3000));
        var messages = new List<AiMessage> { new("system", "policy"), current };
        var error = Assert.Throws<AppException>(() => new AiContextBudget(Settings(4096)).TrimHistoryAndValidate(messages, [], current));
        Assert.Equal("AI_CONTEXT_LIMIT", error.Code);
        Assert.Equal("policy", messages[0].Text);
    }

    [Fact]
    public void OversizedToolResultIsRejectedWithoutBreakingCallResultPair()
    {
        var current = new AiMessage("user", "current");
        var messages = new List<AiMessage> { new("system", "policy"), current,
            new("assistant", Calls: [new("call-id", "tool", "{}")]), new("tool", new string('x', 4000), CallId: "call-id") };
        Assert.Throws<AppException>(() => new AiContextBudget(Settings(4096)).TrimHistoryAndValidate(messages, [], current));
        Assert.Equal(4, messages.Count);
        Assert.Equal(messages[2].Calls![0].Id, messages[3].CallId);
    }

    [Theory]
    [InlineData(1024, 128)]
    [InlineData(2048, 1024)]
    [InlineData(32768, 0)]
    public void InvalidContextConfigurationFailsAtStartup(int context, int reserved) =>
        Assert.Throws<InvalidOperationException>(() => new AiPolicyOptions { MaxContextTokens = context, ReservedContextTokens = reserved }.Validate());

    [Fact]
    public void OutputAndFramingSpaceAreReserved() =>
        Assert.Equal(32768 - 800 - 1024, new AiContextBudget(Settings()).InputAllowance);
}
