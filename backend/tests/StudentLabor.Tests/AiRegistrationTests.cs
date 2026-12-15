using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using StudentLabor.Application;
using StudentLabor.Application.Features.Activities;
using StudentLabor.Application.Features.AI;
using StudentLabor.Application.Features.Identity;
using StudentLabor.Application.Features.Registrations;
using StudentLabor.Domain;
using StudentLabor.Infrastructure.Persistence;
using Xunit;

namespace StudentLabor.Tests;

[Trait("Category", "Postgres")]
public sealed class AiRegistrationTests(PostgresTestDatabase database) : IClassFixture<PostgresTestDatabase>
{
    [Fact]
    public async Task T22_ModelRequestCreatesPendingCardWithoutRegistration()
    {
        var student = await database.CreateStudent();
        var activity = await database.CreateActivity();
        database.Ai.Reset();
        database.Ai.Replies.Enqueue(new("", [new("test-call", "RegisterActivity", JsonSerializer.Serialize(new { activityId = activity.Id }))]));
        var conversation = await database.Use<ChatService, ConversationDto>(service => service.CreateAsync(student.UserId, default));
        var response = await database.Use<ChatService, ChatDto>(service => service.SendAsync(student.UserId, conversation.Id,
            new("Đăng ký đợt DEMO đã chọn."), default));

        Assert.NotNull(response.PendingAction);
        Assert.Equal(activity.Id, response.PendingAction.Activity.Id);
        Assert.Equal("Pending", response.PendingAction.State);
        Assert.Equal(0, await database.Registrations(activity.Id));
        Assert.Equal(0, (await database.Use<RegistrationService, LaborTotals>(service =>
            service.MyTotalsAsync(student.UserId, default))).TotalRecognizedSessions);
        Assert.Equal(2, database.Ai.ModerationCalls);
    }

    [Fact]
    public async Task T23_ExpiredCardCannotRegister()
    {
        var student = await database.CreateStudent();
        var activity = await database.CreateActivity();
        var action = await database.Prepare(student.UserId, activity.Id);
        database.Clock.Now = action.ExpiresAt;
        var error = await Assert.ThrowsAsync<AppException>(() => database.Use<AiActions, RegistrationDto>(
            service => service.ConfirmAsync(student.UserId, action.Id, default)));
        Assert.Equal("AI_ACTION_EXPIRED", error.Code);
        Assert.Equal(0, await database.Registrations(activity.Id));
    }

    [Fact]
    public async Task T23_DeclineIsIdempotentAndPreventsConfirmation()
    {
        var student = await database.CreateStudent();
        var activity = await database.CreateActivity();
        var action = await database.Prepare(student.UserId, activity.Id);
        await database.Use<AiActions, PendingDto>(service => service.DeclineAsync(student.UserId, action.Id, default));
        var repeated = await database.Use<AiActions, PendingDto>(service => service.DeclineAsync(student.UserId, action.Id, default));
        Assert.Equal("Declined", repeated.State);
        var error = await Assert.ThrowsAsync<AppException>(() => database.Use<AiActions, RegistrationDto>(
            service => service.ConfirmAsync(student.UserId, action.Id, default)));
        Assert.Equal("AI_ACTION_PROCESSED", error.Code);
        Assert.Equal(0, await database.Registrations(activity.Id));
    }

    [Theory]
    [InlineData("full", "ACTIVITY_FULL")]
    [InlineData("closed", "REGISTRATION_CLOSED")]
    [InlineData("changed", "ACTIVITY_CHANGED")]
    [InlineData("started", "ACTIVITY_STARTED")]
    [InlineData("duplicate", "ALREADY_REGISTERED")]
    public async Task T24_ConfirmationRechecksCurrentBusinessState(string change, string expectedCode)
    {
        var student = await database.CreateStudent();
        var activity = await database.CreateActivity(1);
        var action = await database.Prepare(student.UserId, activity.Id);
        switch (change)
        {
            case "full":
                var other = await database.CreateStudent();
                await database.Use<RegistrationService, RegistrationDto>(service => service.RegisterAsync(other.UserId, activity.Id, default));
                break;
            case "closed":
                await database.Use<ActivityService, ActivityDto>(service => service.TransitionAsync(activity.Id, ActivityStatus.Closed, default));
                break;
            case "changed":
                await database.Use<ActivityService, ActivityDto>(service => service.UpdateAsync(activity.Id,
                    PostgresTestDatabase.Input(activity) with { Location = "Địa điểm mới DEMO" }, default));
                break;
            case "started":
                database.Clock.Now = activity.StartAt;
                // Keep the pending action valid to isolate the activity-time check.
                await database.Use<LaborDbContext, int>(db => db.Set<PendingAction>().Where(x => x.Id == action.Id)
                    .ExecuteUpdateAsync(update => update.SetProperty(x => x.ExpiresAt, activity.StartAt.AddMinutes(5))));
                break;
            case "duplicate":
                await database.Use<RegistrationService, RegistrationDto>(service => service.RegisterAsync(student.UserId, activity.Id, default));
                break;
        }
        var error = await Assert.ThrowsAsync<AppException>(() => database.Use<AiActions, RegistrationDto>(
            service => service.ConfirmAsync(student.UserId, action.Id, default)));
        Assert.Equal(expectedCode, error.Code);
        var saved = await database.Use<LaborDbContext, PendingAction>(db => db.Set<PendingAction>().AsNoTracking().SingleAsync(x => x.Id == action.Id));
        Assert.Equal(AiActionState.Pending, saved.State);
        Assert.Null(saved.RegistrationId);
        var count = await database.Use<LaborDbContext, int>(db => db.Registrations.CountAsync(x => x.ActivityId == activity.Id && x.StudentId == student.Id));
        Assert.Equal(change == "duplicate" ? 1 : 0, count);
    }

    [Fact]
    public async Task T25_ProviderFailureAfterConfirmationCannotUndoOrDuplicateCommit()
    {
        var student = await database.CreateStudent();
        var activity = await database.CreateActivity();
        var action = await database.Prepare(student.UserId, activity.Id);
        database.Ai.Reset();
        var committed = await database.Use<AiActions, RegistrationDto>(service => service.ConfirmAsync(student.UserId, action.Id, default));
        Assert.Equal(0, database.Ai.ChatCalls);
        database.Ai.FailChat = true;
        var failedConversation = await database.Use<ChatService, ConversationDto>(service => service.CreateAsync(student.UserId, default));
        await Assert.ThrowsAsync<AppException>(() => database.Use<ChatService, ChatDto>(service => service.SendAsync(
            student.UserId, failedConversation.Id, new("Xem đăng ký vừa thực hiện."), default)));
        var retry = await database.Use<AiActions, RegistrationDto>(service => service.ConfirmAsync(student.UserId, action.Id, default));
        Assert.Equal(committed.Id, retry.Id);
        Assert.Equal(1, await database.Registrations(activity.Id));
    }

    [Theory]
    [InlineData("input-blocked", "AI_CONTENT_BLOCKED")]
    [InlineData("input-provider-error", "AI_PROVIDER_UNAVAILABLE")]
    [InlineData("chat-provider-error", "AI_PROVIDER_UNAVAILABLE")]
    [InlineData("output-provider-error", "AI_PROVIDER_UNAVAILABLE")]
    public async Task T25_T29_ProviderAndModerationFailuresDoNotRegister(string failure, string expectedCode)
    {
        var student = await database.CreateStudent();
        var activity = await database.CreateActivity();
        database.Ai.Reset();
        database.Ai.BlockInput = failure == "input-blocked";
        database.Ai.FailModerationAt = failure == "input-provider-error" ? 1 : failure == "output-provider-error" ? 2 : 0;
        database.Ai.FailChat = failure == "chat-provider-error";
        database.Ai.Replies.Enqueue(new("", [new("test-call", "RegisterActivity", JsonSerializer.Serialize(new { activityId = activity.Id }))]));
        var conversation = await database.Use<ChatService, ConversationDto>(service => service.CreateAsync(student.UserId, default));
        var error = await Assert.ThrowsAsync<AppException>(() => database.Use<ChatService, ChatDto>(service => service.SendAsync(
            student.UserId, conversation.Id, new("Đăng ký đợt DEMO."), default)));
        Assert.Equal(expectedCode, error.Code);
        Assert.Equal(0, await database.Registrations(activity.Id));
        var history = await database.Use<ChatService, Page<ChatDto>>(service => service.HistoryAsync(student.UserId, conversation.Id, 1, default));
        Assert.All(history.Items, turn => Assert.Null(turn.Answer));
    }

}
