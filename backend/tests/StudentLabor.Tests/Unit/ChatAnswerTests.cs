using System.Text.Json;
using StudentLabor.Application.Features.AI;
using StudentLabor.Domain;
using Xunit;

namespace StudentLabor.Tests.Unit;

/// <summary>Answers built from tool data, small talk and wider policy retrieval (spec MO_RONG 8.1).</summary>
public sealed class ChatAnswerTests
{
    [Theory]
    [InlineData("chào bạn", "Chào bạn!")]
    [InlineData("Xin chào!", "Chào bạn!")]
    [InlineData("hello", "Chào bạn!")]
    [InlineData("cảm ơn bạn nhiều nhé", "Không có gì")]
    [InlineData("ok, cảm ơn ạ", "Không có gì")]
    [InlineData("Bạn có thể giúp tôi những gì?", "Tôi có thể giúp bạn")]
    [InlineData("bạn làm được gì", "Tôi có thể giúp bạn")]
    public async Task SmallTalkIsAnsweredWithoutCallingTheModel(string question, string expected)
    {
        var s = new ApplicationScenario();
        var reply = await AskAsync(s, question);

        Assert.StartsWith(expected, reply.Answer);
        Assert.Empty(s.Provider.Requests);
        Assert.Equal(2, s.Provider.Moderations);
    }

    [Theory]
    [InlineData("chào bạn, tôi còn thiếu mấy buổi?")]
    [InlineData("cảm ơn, vậy hủy đăng ký thế nào?")]
    [InlineData("bạn có thể giúp tôi đăng ký đợt này không")]
    public async Task QuestionsThatStartPolitelyStillReachTheModel(string question)
    {
        var s = new ApplicationScenario();
        await AskAsync(s, question);
        Assert.NotEmpty(s.Provider.Requests);
    }

    [Fact]
    public async Task ModelWordingIsShownWhenItsNumbersComeFromToolData()
    {
        var s = WithCredits(3);
        Call(s, "GetMyLaborTotals");
        Reply(s, "Bạn đã có 3 buổi và còn thiếu 15 buổi so với mốc DEMO 18 buổi.");

        var reply = await AskAsync(s, "Tôi còn thiếu mấy buổi?");

        Assert.Equal("Bạn đã có 3 buổi và còn thiếu 15 buổi so với mốc DEMO 18 buổi.", reply.Answer);
        Assert.NotNull(reply.CardsJson);
    }

    [Theory]
    [InlineData("Bạn đã có 99 buổi.")]
    [InlineData("Tôi đã đăng ký giúp bạn rồi.")]
    [InlineData("Tôi đã hủy đợt này cho bạn.")]
    [InlineData("Đã đăng ký đợt này thành công.")]
    [InlineData("Bạn có 3 buổi 点名")]
    public async Task UnverifiedWordingIsReplacedByTheBackendSummary(string answer)
    {
        var s = WithCredits(3);
        Call(s, "GetMyLaborTotals");
        Reply(s, answer);

        var reply = await AskAsync(s, "Tôi còn thiếu mấy buổi?");

        Assert.Equal("Bạn đã được công nhận 3 buổi, còn thiếu 15 buổi so với mốc DEMO 18 buổi.", reply.Answer);
        Assert.Empty(s.Store.Registrations);
    }

    [Fact]
    public async Task ActivityIdentifierDigitsDoNotCountAsEvidence()
    {
        var s = new ApplicationScenario();
        Call(s, "GetActivityDetails", JsonSerializer.Serialize(new { activityId = s.Store.Activity.Id }));
        Reply(s, $"Mã đợt là {s.Store.Activity.Id}.");

        var reply = await AskAsync(s, "Cho tôi xem chi tiết đợt");

        Assert.DoesNotContain(s.Store.Activity.Id.ToString(), reply.Answer);
        Assert.Contains(s.Store.Activity.Title, reply.Answer);
    }

    [Fact]
    public async Task ModelReceivesVietnamTimeAndEligibilityInWords()
    {
        var s = new ApplicationScenario();
        s.Store.Activity.GenderEligibility = GenderEligibility.MaleOnly;
        s.Store.Activity.WorkIntensity = WorkIntensity.Heavy;
        Call(s, "GetActivityDetails", JsonSerializer.Serialize(new { activityId = s.Store.Activity.Id }));

        await AskAsync(s, "Đợt này làm gì?");

        var tool = s.Provider.Requests[^1].Messages.Single(message => message.Role == "tool").Text!;
        using var json = JsonDocument.Parse(tool);
        var data = json.RootElement.GetProperty("data");
        var local = s.Store.Activity.StartAt.ToOffset(TimeSpan.FromHours(7));
        string[] weekdays = ["Chủ nhật", "Thứ Hai", "Thứ Ba", "Thứ Tư", "Thứ Năm", "Thứ Sáu", "Thứ Bảy"];
        Assert.Equal($"{local:HH:mm} {weekdays[(int)local.DayOfWeek]} {local:dd}/{local:MM}/{local:yyyy}",
            data.GetProperty("startAt").GetString());
        Assert.Equal("Chỉ sinh viên nam", data.GetProperty("genderEligibility").GetString());
        Assert.Equal("Việc nặng", data.GetProperty("workIntensity").GetString());
        Assert.False(data.GetProperty("canRegister").GetBoolean());
        Assert.Contains("giới tính", data.GetProperty("cannotRegisterReason").GetString());
    }

    [Fact]
    public async Task QuestionsOutsideTheOldTopicListAlsoSearchTheDocuments()
    {
        var s = new ApplicationScenario();
        var citation = new Citation(Guid.NewGuid(), "DEMO", "DEMO — Quên mật khẩu", "1.8", true);
        s.Store.SearchHits = [new(citation, "Chọn Quên mật khẩu và nhập mã sinh viên.", .55)];
        s.Settings = s.Settings with { MaxCosineDistance = .6 };
        s.Provider.Replies.Enqueue(new("Chưa tra cứu.", []));
        Reply(s, "Chọn Quên mật khẩu rồi nhập mã sinh viên.", citation.ChunkId);

        var reply = await AskAsync(s, "Em quên mật khẩu");

        Assert.Single(reply.Citations);
        Assert.Contains("Quên mật khẩu", reply.Answer);
    }

    [Fact]
    public async Task MissingEvidenceSuggestsWhatToAsk()
    {
        var s = new ApplicationScenario();
        Reply(s, "Học phí là 5 triệu đồng.");

        var reply = await AskAsync(s, "Học phí kỳ này bao nhiêu?");

        Assert.Contains("chưa tìm thấy", reply.Answer);
        Assert.Contains("Góp ý & phản hồi", reply.Answer);
        Assert.DoesNotContain("triệu", reply.Answer);
    }

    [Fact]
    public async Task PersonalDataIsStillShownWhenThePolicyPartHasNoSource()
    {
        var s = WithCredits(3);
        s.Provider.Replies.Enqueue(new("", [new("totals", "GetMyLaborTotals", "{}"),
            new("search", "SearchLaborPolicies", """{"query":"nhận giấy"}""")]));

        var reply = await AskAsync(s, "Tôi đủ buổi chưa, nhận giấy ở đâu?");

        Assert.Contains("còn thiếu 15 buổi", reply.Answer);
        Assert.Contains("chưa tìm thấy", reply.Answer);
        Assert.NotNull(reply.CardsJson);
    }

    [Fact]
    public async Task TooWideDateRangeTellsTheModelHowToRetry()
    {
        var s = new ApplicationScenario();
        Call(s, "GetMyRegistrations", """{"from":"2027-01-01","to":"2027-12-31"}""");

        await AskAsync(s, "Sắp tới tôi có lịch nào?");

        var tool = System.Text.RegularExpressions.Regex.Unescape(s.Provider.Requests[^1].Messages.Single(x => x.Role == "tool").Text!);
        Assert.Contains("AI_TOOL_ARGUMENTS_INVALID", tool);
        Assert.Contains("tối đa 30 ngày", tool);
    }

    [Fact]
    public async Task SessionNumbersReachTheModelWithoutTrailingZeros()
    {
        var s = new ApplicationScenario(18);
        s.Store.Credits.Add(new() { StudentId = s.Store.Student.Id, Sessions = 2.50m });
        Call(s, "GetMyLaborTotals");
        Reply(s, "Bạn có 99 buổi.");

        var reply = await AskAsync(s, "Tôi còn thiếu mấy buổi?");

        Assert.Contains("\"totalRecognizedSessions\":2.5,", s.Provider.Requests[^1].Messages.Single(x => x.Role == "tool").Text);
        Assert.Contains("còn thiếu 15,5 buổi", reply.Answer);
    }

    [Theory]
    [InlineData(1, "Sắp diễn ra")]
    [InlineData(-3, "Đã qua")]
    public async Task RegistrationsSayWhetherTheyAreStillAhead(int startsInDays, string timing)
    {
        var s = new ApplicationScenario();
        s.Store.Activity.StartAt = s.Clock.Now.AddDays(startsInDays);
        s.Store.Activity.EndAt = s.Store.Activity.StartAt.AddHours(2);
        s.Store.Registrations.Add(new() { ActivityId = s.Store.Activity.Id, StudentId = s.Store.Student.Id });
        Call(s, "GetMyRegistrations");

        await AskAsync(s, "Lịch lao động của tôi");

        Assert.Contains(timing, System.Text.RegularExpressions.Regex.Unescape(
            s.Provider.Requests[^1].Messages.Single(x => x.Role == "tool").Text!));
    }

    private static ApplicationScenario WithCredits(int sessions)
    {
        var s = new ApplicationScenario(18);
        s.Store.Credits.Add(new() { StudentId = s.Store.Student.Id, Sessions = sessions });
        return s;
    }

    private static void Call(ApplicationScenario s, string tool, string arguments = "{}") =>
        s.Provider.Replies.Enqueue(new("", [new("call", tool, arguments)]));

    private static void Reply(ApplicationScenario s, string answer, params Guid[] citations) =>
        s.Provider.Replies.Enqueue(new(JsonSerializer.Serialize(new { answer, citationChunkIds = citations }), []));

    private static async Task<ChatDto> AskAsync(ApplicationScenario s, string question)
    {
        var conversation = await s.Chat.CreateAsync(s.Store.Student.UserId, default);
        return await s.Chat.SendAsync(s.Store.Student.UserId, conversation.Id, new(question), default);
    }
}
