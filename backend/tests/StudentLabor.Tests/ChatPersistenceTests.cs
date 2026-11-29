using System.Text.Json;
using StudentLabor.Application;
using StudentLabor.Application.Features.AI;
using StudentLabor.Domain;
using Xunit;

namespace StudentLabor.Tests;

[Trait("Category", "Postgres")]
public sealed class ChatPersistenceTests(PostgresTestDatabase database) : IClassFixture<PostgresTestDatabase>
{
    [Fact]
    public async Task T20_VerifiedActivityContextSurvivesNewScopesAndOtherConversationsStayIsolated()
    {
        var student = await database.CreateStudent();
        var other = await database.CreateStudent();
        var activity = await database.CreateActivity();
        var own = await database.Use<ChatService, ConversationDto>(service => service.CreateAsync(student.UserId, default));
        var foreign = await database.Use<ChatService, ConversationDto>(service => service.CreateAsync(other.UserId, default));
        await database.Use<IAiRepository, int>(async repository =>
        {
            await repository.AddTurnAsync(new() { ConversationId = foreign.Id, Question = "FOREIGN PRIVATE TEST DEMO", Answer = "FOREIGN ANSWER", CreatedAt = database.Clock.GetUtcNow() }, default);
            await repository.SaveAsync(default);
            return 0;
        });
        database.Ai.Replies.Enqueue(new("", [new("details", "GetActivityDetails", JsonSerializer.Serialize(new { activityId = activity.Id }))]));
        await database.Use<ChatService, ChatDto>(service => service.SendAsync(student.UserId, own.Id, new("Chi tiết đợt TEST DEMO"), default));
        database.Ai.Reset();
        database.Clock.Now = database.Clock.GetUtcNow().AddSeconds(1);
        database.Ai.Replies.Enqueue(new("", [new("remaining", "GetRemainingSlots", JsonSerializer.Serialize(new { activityId = activity.Id }))]));
        var second = await database.Use<ChatService, ChatDto>(service => service.SendAsync(student.UserId, own.Id, new("Đợt đó còn chỗ không?"), default));
        Assert.Contains(database.Ai.ObservedMessages, message => message.Role == "assistant" && message.Text?.Contains(activity.Id.ToString(), StringComparison.Ordinal) == true);
        Assert.DoesNotContain(database.Ai.ObservedMessages, message => message.Text?.Contains("FOREIGN", StringComparison.Ordinal) == true);
        Assert.Contains(activity.Id.ToString(), second.CardsJson);
        var reloaded = await database.Use<ChatService, Page<ChatDto>>(service => service.HistoryAsync(student.UserId, own.Id, 1, default));
        Assert.Equal(2, reloaded.Items.Count);
        var forbidden = await Assert.ThrowsAsync<AppException>(() => database.Use<ChatService, Page<ChatDto>>(service => service.HistoryAsync(other.UserId, own.Id, 1, default)));
        Assert.Equal("CONVERSATION_NOT_FOUND", forbidden.Code);
    }
}
