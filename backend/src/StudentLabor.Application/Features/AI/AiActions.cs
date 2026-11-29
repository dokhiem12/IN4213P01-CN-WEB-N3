using System.Text.Json;
using StudentLabor.Application.Features.Activities;
using StudentLabor.Application.Features.Registrations;
using StudentLabor.Domain;

namespace StudentLabor.Application.Features.AI;

public sealed class AiActions(IAiRepository repository, RegistrationService registrations, ITransaction transaction,
    TimeProvider clock, AiSettings settings)
{
    public async Task<PendingAction> PrepareAsync(Guid userId, Guid conversationId, Guid activityId, CancellationToken ct)
    {
        var activity = await registrations.GetDetailsAsync(userId, activityId, ct);
        if (activity.RegistrationBlockCode is { } blocked) throw RegistrationRules.Error(blocked);
        var action = new PendingAction
        {
            UserId = userId,
            ConversationId = conversationId,
            ActivityId = activityId,
            SnapshotJson = JsonSerializer.Serialize(ActivitySnapshot.From(activity)),
            ExpiresAt = clock.GetUtcNow().AddMinutes(settings.PendingMinutes)
        };
        await repository.AddActionAsync(action, ct);
        return action;
    }

    public Task<RegistrationDto> ConfirmAsync(Guid userId, Guid id, CancellationToken ct) =>
        transaction.RunAsync(async token =>
        {
            var action = await RequireAsync(userId, id, token);
            if (action.State == AiActionState.Confirmed)
                return new RegistrationDto(action.RegistrationId!.Value, action.ActivityId,
                    RegistrationStatus.Registered, action.RemainingSlots!.Value);
            EnsurePending(action);
            var result = await registrations.RegisterAsync(userId, action.ActivityId, token, Snapshot(action));
            action.State = AiActionState.Confirmed;
            action.RegistrationId = result.Id;
            action.RemainingSlots = result.RemainingSlots;
            return result;
        }, ct);

    public Task<PendingDto> DeclineAsync(Guid userId, Guid id, CancellationToken ct) =>
        transaction.RunAsync(async token =>
        {
            var action = await RequireAsync(userId, id, token);
            if (action.State != AiActionState.Declined)
            {
                EnsurePending(action);
                action.State = AiActionState.Declined;
            }
            return Describe(action);
        }, ct);

    public PendingDto Describe(PendingAction action) => new(action.Id, "RegisterActivity", Snapshot(action),
        action.ExpiresAt, action.State == AiActionState.Pending && action.ExpiresAt <= clock.GetUtcNow()
            ? "Expired" : action.State.ToString());

    private static ActivitySnapshot Snapshot(PendingAction action) =>
        JsonSerializer.Deserialize<ActivitySnapshot>(action.SnapshotJson)!;

    private void EnsurePending(PendingAction action)
    {
        if (action.State != AiActionState.Pending)
            throw new AppException("AI_ACTION_PROCESSED", "Yêu cầu này đã được xử lý.");
        if (action.ExpiresAt <= clock.GetUtcNow())
            throw new AppException("AI_ACTION_EXPIRED", "Xác nhận đã hết hạn. Hãy yêu cầu trợ lý tạo thẻ mới.");
    }

    private async Task<PendingAction> RequireAsync(Guid userId, Guid id, CancellationToken ct) =>
        await repository.GetActionAsync(userId, id, true, ct)
            ?? throw AppException.Missing("AI_ACTION_NOT_FOUND", "Không tìm thấy yêu cầu xác nhận.");
}
