using System.Text.Json;
using StudentLabor.Application;
using StudentLabor.Application.Features.AI;
using Xunit;

namespace StudentLabor.Tests.Unit;

public sealed class KnowledgeTests
{
    [Theory]
    [InlineData("empty")]
    [InlineData("wrong-dimensions")]
    [InlineData("zero")]
    [InlineData("nan")]
    public async Task T26_InvalidEmbeddingDoesNotPublish(string change)
    {
        var s = new ApplicationScenario();
        s.Provider.Embedding = _ => change switch { "empty" => [], "wrong-dimensions" => [1, 0], "zero" => [0, 0, 0], _ => [float.NaN, 0, 0] };
        var error = await Assert.ThrowsAsync<AppException>(() => s.Knowledge.IngestAsync(Input("# DEMO\nQuy trình DEMO"), default));
        Assert.Equal("AI_EMBEDDING_INVALID", error.Code);
        Assert.Equal(0, s.Store.PublishCalls);
    }

    [Fact]
    public async Task T26_FailureOnLaterChunkPreservesPreviousIndex()
    {
        var s = new ApplicationScenario();
        await s.Knowledge.IngestAsync(Input("# DEMO\nPhiên bản một"), default);
        var original = s.Store.PublishedIndex;
        var calls = 0;
        s.Provider.Embedding = _ => ++calls == 2 ? throw new AppException("AI_PROVIDER_UNAVAILABLE", "TEST only", 503) : [1, 0, 0];
        await Assert.ThrowsAsync<AppException>(() => s.Knowledge.IngestAsync(Input("# DEMO\n" + string.Join(' ', Enumerable.Repeat("Tài liệu DEMO", 200))) with { Version = "2" }, default));
        Assert.Equal(original, s.Store.PublishedIndex);
        Assert.Equal(1, s.Store.PublishCalls);
    }

    [Fact]
    public async Task T26_ReingestNormalizedDocumentDoesNotRepublish()
    {
        var s = new ApplicationScenario();
        Assert.Equal(1, await s.Knowledge.IngestAsync(Input("# DEMO\r\nNội dung DEMO\r\n"), default));
        Assert.Equal(0, await s.Knowledge.IngestAsync(Input("# DEMO\nNội dung DEMO\n"), default));
        Assert.Equal(1, s.Store.PublishCalls);
    }

    [Fact]
    public async Task T26_MetadataMustIdentifySourceAndVersion()
    {
        var s = new ApplicationScenario();
        var error = await Assert.ThrowsAsync<AppException>(() => s.Knowledge.IngestAsync(Input("DEMO") with { Version = " " }, default));
        Assert.Equal("VALIDATION_ERROR", error.Code);
        Assert.Equal(0, s.Store.PublishCalls);
    }

    [Theory]
    [InlineData(.1, true)]
    [InlineData(.45, true)]
    [InlineData(.46, false)]
    [InlineData(double.NaN, false)]
    public async Task T26_RetrievalRejectsDistantAndNonfiniteScores(double distance, bool included)
    {
        var s = new ApplicationScenario();
        s.Store.SearchHits = [new(new(Guid.NewGuid(), "DEMO", "DEMO", "1", true), "DEMO", distance)];
        Assert.Equal(included ? 1 : 0, (await s.Knowledge.SearchAsync("DEMO", Guid.NewGuid(), default)).Count);
    }

    [Theory]
    [InlineData("valid")]
    [InlineData("foreign-citation")]
    [InlineData("invented-number")]
    [InlineData("no-evidence")]
    [InlineData("foreign-script")]
    public async Task T27_AnswersRequireCurrentCitationsAndSupportedNumbers(string scenario)
    {
        var s = new ApplicationScenario();
        var citation = new Citation(Guid.NewGuid(), "Quy trình DEMO", "Vắng", "1", true);
        if (scenario != "no-evidence") s.Store.SearchHits = [new(citation, "Trong DEMO, sinh viên vắng mặt được công nhận 0 giờ.", .1)];
        s.Provider.Replies.Enqueue(new("", [new("search", "SearchLaborPolicies", """{"query":"Vắng"}""") ]));
        s.Provider.Replies.Enqueue(new(JsonSerializer.Serialize(new
        {
            answer = scenario == "invented-number" ? "Phải hoàn thành 999 giờ." : scenario == "foreign-script" ? "Vắng được 0 giờ 点名" : "Trong DEMO, vắng mặt được 0 giờ.",
            citationChunkIds = new[] { scenario == "foreign-citation" ? Guid.NewGuid() : citation.ChunkId }
        }), []));
        var conversation = await s.Chat.CreateAsync(s.Store.Student.UserId, default);
        var reply = await s.Chat.SendAsync(s.Store.Student.UserId, conversation.Id, new("Vắng mặt thì được mấy giờ?"), default);
        if (scenario == "valid")
        {
            Assert.Single(reply.Citations);
            Assert.Contains("DEMO", reply.Answer);
        }
        else
        {
            Assert.Empty(reply.Citations);
            Assert.DoesNotContain("999", reply.Answer);
            Assert.Contains("chưa tìm thấy", reply.Answer);
        }
    }

    [Fact]
    public async Task T27_OneBoundedRepairCanCorrectLanguageAndKeepVerifiedCitation()
    {
        var s = new ApplicationScenario();
        var citation = new Citation(Guid.NewGuid(), "DEMO", "Vắng", "1", true);
        s.Store.SearchHits = [new(citation, "Vắng mặt được 0 giờ trong DEMO.", .1)];
        s.Provider.Replies.Enqueue(new("", [new("search", "SearchLaborPolicies", """{"query":"Vắng"}""") ]));
        foreach (var answer in new[] { "Vắng 0 giờ 点名", "Trong DEMO, vắng mặt được 0 giờ." })
            s.Provider.Replies.Enqueue(new(JsonSerializer.Serialize(new { answer, citationChunkIds = new[] { citation.ChunkId } }), []));
        var conversation = await s.Chat.CreateAsync(s.Store.Student.UserId, default);
        var reply = await s.Chat.SendAsync(s.Store.Student.UserId, conversation.Id, new("Quy định vắng mặt"), default);
        Assert.Single(reply.Citations);
        Assert.DoesNotContain("点名", reply.Answer);
        Assert.Equal(3, s.Provider.Requests.Count);
    }

    [Fact]
    public async Task ExpandedDemoSourceIsIdentifiedAsDesignInTheAnswer()
    {
        var s = new ApplicationScenario();
        var citation = new Citation(Guid.NewGuid(), "Quy trình lao động DEMO", "Mở rộng DEMO — Tự hủy đăng ký", "1.3", true);
        s.Store.SearchHits = [new(citation, "Tự hủy khi còn ít nhất 24 giờ.", .1)];
        s.Provider.Replies.Enqueue(new("", [new("search", "SearchLaborPolicies", """{"query":"hạn tự hủy"}""")]));
        s.Provider.Replies.Enqueue(new(JsonSerializer.Serialize(new
        {
            answer = "Sinh viên tự hủy khi còn ít nhất 24 giờ.",
            citationChunkIds = new[] { citation.ChunkId }
        }), []));

        var conversation = await s.Chat.CreateAsync(s.Store.Student.UserId, default);
        var reply = await s.Chat.SendAsync(s.Store.Student.UserId, conversation.Id, new("Tự hủy lao động trước bao lâu?"), default);

        Assert.Equal(citation, Assert.Single(reply.Citations));
        Assert.Contains("đang ở mức thiết kế", reply.Answer);
    }

    [Fact]
    public async Task PolicyLookupStillFindsSourcesWhenModelSkipsToolCalling()
    {
        var s = new ApplicationScenario();
        var citation = new Citation(Guid.NewGuid(), "Quy trình lao động DEMO", "Mở rộng DEMO — Gửi hồ sơ", "1.3", true);
        s.Store.SearchHits = [new(citation, "Theo bản mở rộng, có thể gửi hồ sơ khi đủ 18 buổi.", .1)];
        s.Provider.Replies.Enqueue(new("Chưa tra cứu.", []));
        s.Provider.Replies.Enqueue(new(JsonSerializer.Serialize(new
        {
            answer = "Mốc gửi hồ sơ là 18 buổi.",
            citationChunkIds = new[] { citation.ChunkId }
        }), []));
        var conversation = await s.Chat.CreateAsync(s.Store.Student.UserId, default);
        var reply = await s.Chat.SendAsync(s.Store.Student.UserId, conversation.Id, new("Hồ sơ gửi lên khoa cần mấy buổi?"), default);

        Assert.Equal(citation, Assert.Single(reply.Citations));
        Assert.Contains("đang ở mức thiết kế", reply.Answer);
        Assert.Equal(2, s.Provider.Requests.Count);
        Assert.Null(reply.PendingAction);
    }

    [Theory]
    [InlineData("Trường thực tế bắt buộc phải có bao nhiêu buổi lao động mới được tốt nghiệp?")]
    [InlineData("Để tốt nghiệp, em phải lao động mấy buổi?")]
    public async Task GraduationQuestionsDoNotConfuseTheDemoTargetWithSchoolPolicy(string question)
    {
        var s = new ApplicationScenario();
        var conversation = await s.Chat.CreateAsync(s.Store.Student.UserId, default);

        var reply = await s.Chat.SendAsync(s.Store.Student.UserId, conversation.Id, new(question), default);

        Assert.Empty(s.Provider.Requests);
        Assert.Empty(reply.Citations);
        Assert.Null(reply.CardsJson);
        Assert.Contains("chưa có quy định chính thức", reply.Answer);
    }

    private static KnowledgeInput Input(string markdown) => new("unit-demo", "Quy trình DEMO", "1", true, markdown);
}
