using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using StudentLabor.Application;
using StudentLabor.Application.Features.Feedback;
using StudentLabor.Domain;
using Xunit;

namespace StudentLabor.Tests;

[Trait("Category", "Postgres")]
public sealed class FeedbackTests(ApiTestFixture fixture) : IClassFixture<ApiTestFixture>
{
    private const string Mine = "/api/students/me/feedback";
    private const string Inbox = "/api/admin/feedback";
    private const string Student = "sinhvien1";
    private const string Other = "demo.student.b";

    private async Task<HttpResponseMessage> Send(string username, string path, object? body = null)
    {
        var login = await fixture.LoginAsync(username);
        using var request = new HttpRequestMessage(body == null ? HttpMethod.Get : HttpMethod.Post, path);
        request.Headers.Authorization = new("Bearer", login.AccessToken);
        if (body != null) request.Content = JsonContent.Create(body);
        return await fixture.Client.SendAsync(request);
    }

    private async Task<T> Read<T>(string username, string path)
    {
        using var response = await Send(username, path);
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<T>())!;
    }

    [Fact]
    public async Task OnlyAdminCanReviewACompletedParticipantOnceAndOnlyThatStudentSeesIt()
    {
        const string history = "/api/students/me/registrations";
        var rows = (await Read<Page<JsonElement>>(Student, history)).Items;
        var completed = rows.Single(x => x.GetProperty("status").GetString() == "Completed");
        Assert.False(completed.TryGetProperty("canReview", out _));
        var open = rows.First(x => x.GetProperty("status").GetString() == "Registered");
        var id = completed.GetProperty("activityId").GetGuid();
        var registrationId = completed.GetProperty("id").GetGuid();
        var roster = $"/api/admin/activities/{id}/registrations";
        var path = $"{roster}/{registrationId}/review";
        var review = new ReviewInput(4, "  Chủ động hỗ trợ nhóm  ");
        Assert.True((await Read<Page<JsonElement>>("admin", roster)).Items
            .Single(x => x.GetProperty("id").GetGuid() == registrationId).GetProperty("canReview").GetBoolean());
        Assert.Equal(HttpStatusCode.Forbidden, (await Send(Student, path, review)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await Send(Other, path, review)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await Send(Student, Mine,
            new { activityId = id, rating = 4, message = "Test" })).StatusCode);
        var openRoster = $"/api/admin/activities/{open.GetProperty("activityId")}/registrations";
        Assert.Equal(HttpStatusCode.Conflict, (await Send("admin", $"{openRoster}/{registrationId}/review", review)).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await Send("admin", $"{openRoster}/{open.GetProperty("id")}/review", review)).StatusCode);
        foreach (var rating in new int?[] { null, 0, 6 })
            Assert.Equal(HttpStatusCode.BadRequest, (await Send("admin", path, new { rating })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await Send("admin", path, review with { Comment = new string('x', 1001) })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await Send("admin", path, new { rating = 5, reviewedBy = Guid.NewGuid() })).StatusCode);

        var responses = await Task.WhenAll(Send("admin", path, review), Send("admin", path, review));
        Assert.Single(responses, r => r.StatusCode == HttpStatusCode.NoContent);
        Assert.Single(responses, r => r.StatusCode == HttpStatusCode.Conflict);
        var updated = (await Read<Page<JsonElement>>(Student, history)).Items.Single(x => x.GetProperty("activityId").GetGuid() == id);
        Assert.Equal(completed.GetProperty("recognizedSessions").GetDecimal(), updated.GetProperty("recognizedSessions").GetDecimal());
        var received = updated.GetProperty("review");
        Assert.Equal(4, received.GetProperty("rating").GetInt32());
        Assert.Equal("Chủ động hỗ trợ nhóm", received.GetProperty("comment").GetString());
        var participant = (await Read<Page<JsonElement>>("admin", roster)).Items
            .Single(x => x.GetProperty("id").GetGuid() == registrationId);
        Assert.False(participant.GetProperty("canReview").GetBoolean());
        Assert.Equal(received.GetRawText(), participant.GetProperty("review").GetRawText());
        Assert.DoesNotContain((await Read<Page<JsonElement>>(Other, history)).Items,
            x => x.GetProperty("review").ValueKind != JsonValueKind.Null);
        Assert.DoesNotContain((await Read<Page<FeedbackItem>>("admin", Inbox)).Items, x => x.ActivityId == id);
    }

    [Fact]
    public async Task SuggestionsAndSingleReplyArePrivateAndRoleChecked()
    {
        Assert.Equal(HttpStatusCode.Unauthorized, (await fixture.Client.GetAsync(Mine)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await Send(Student, Inbox)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await Send("admin", Mine, new { message = "test" })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await Send(Student, Mine, new { studentId = Guid.NewGuid(), message = "test" })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await Send(Student, Mine, new { rating = 2, message = "test" })).StatusCode);
        foreach (var message in new[] { " ", new string('x', 1001), "a\0b" })
            Assert.Equal(HttpStatusCode.BadRequest, (await Send(Student, Mine, new { message })).StatusCode);
        foreach (var message in new[] { "Góp ý DEMO", "Góp ý khác" })
        {
            using var createdRes = await Send(Student, Mine, new { message });
            Assert.Equal(HttpStatusCode.Created, createdRes.StatusCode);
            var created = (await createdRes.Content.ReadFromJsonAsync<FeedbackItem>())!;
            Assert.NotEqual(Guid.Empty, created.Id);
            Assert.Equal(message, created.Message);
            Assert.Null(created.Reply);
        }
        var myList = await Read<Page<FeedbackItem>>(Student, Mine);
        Assert.Contains(myList.Items, x => x.Message == "Góp ý DEMO");
        Assert.Contains(myList.Items, x => x.Message == "Góp ý khác");

        var pending = await Read<Page<FeedbackItem>>("admin", Inbox + "?replied=false");
        var item = pending.Items.Single(x => x.Message == "Góp ý DEMO");
        Assert.Null(item.Rating);
        Assert.Null(item.ActivityId);
        var path = $"{Inbox}/{item.Id}/reply";
        var input = new ReplyInput("Cảm ơn bạn!");
        Assert.Equal(HttpStatusCode.Forbidden, (await Send(Student, path, input)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await Send("admin", path, new { reply = "  " })).StatusCode);
        var responses = await Task.WhenAll(Send("admin", path, input), Send("admin", path, input));
        Assert.Single(responses, r => r.StatusCode == HttpStatusCode.NoContent);
        Assert.Single(responses, r => r.StatusCode == HttpStatusCode.Conflict);
        Assert.Equal(HttpStatusCode.Conflict, (await Send("admin", path, new { reply = "Ghi đè" })).StatusCode);
        var answered = (await Read<Page<FeedbackItem>>(Student, Mine + "?replied=true")).Items.Single(x => x.Id == item.Id);
        Assert.Equal(input.Reply, answered.Reply);
        Assert.NotNull(answered.RepliedAt);
        Assert.DoesNotContain((await Read<Page<FeedbackItem>>("admin", Inbox + "?replied=false")).Items, x => x.Id == item.Id);
        Assert.DoesNotContain((await Read<Page<FeedbackItem>>(Other, Mine)).Items, x => x.Id == item.Id);
    }
}

public sealed class ReviewEligibilityTests
{
    [Fact]
    public void ReviewRequiresFinalRegistrationAndActivity()
    {
        foreach (var activity in Enum.GetValues<ActivityStatus>())
        foreach (var registration in Enum.GetValues<RegistrationStatus>())
            Assert.Equal(activity == ActivityStatus.Completed && registration == RegistrationStatus.Completed,
                ParticipationReview.CanReview(activity, registration));
    }
}
