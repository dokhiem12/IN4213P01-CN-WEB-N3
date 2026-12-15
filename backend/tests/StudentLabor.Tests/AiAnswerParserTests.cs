using StudentLabor.Application.Features.AI;
using Xunit;
namespace StudentLabor.Tests;

public sealed class AiAnswerParserTests
{
    [Theory]
    [InlineData("""{"answer":"DEMO","citationChunkIds":[]}""")]
    [InlineData("Giải thích trước phản hồi.\n{\"answer\":\"DEMO\",\"citationChunkIds\":[]}")]
    [InlineData("```json\n{\"answer\":\"DEMO\",\"citationChunkIds\":[]}\n```")]
    public void AcceptsValidatedJsonWithProviderFormatting(string input) =>
        Assert.Equal("DEMO", AiAnswerParser.Parse(input)?.Answer);

    [Theory]
    [InlineData("""{"answer":"DEMO","citationChunkIds":[]} {"answer":"Other","citationChunkIds":[]}""")]
    [InlineData("""{"answer":"DEMO","citationChunkIds":["fabricated-id"]}""")]
    [InlineData("""{"answer":"DEMO","answer":"Other","citationChunkIds":[]}""")]
    [InlineData("""{"answer":"DEMO","citationChunkIds":[],"extra":true}""")]
    [InlineData("""{"answer":"DEMO"}""")]
    [InlineData("plain text")]
    public void RejectsAmbiguousOrInvalidPayload(string input) => Assert.Null(AiAnswerParser.Parse(input));
}
