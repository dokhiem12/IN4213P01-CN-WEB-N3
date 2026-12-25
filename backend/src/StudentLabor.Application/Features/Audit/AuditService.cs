using StudentLabor.Domain;

namespace StudentLabor.Application.Features.Audit;

public sealed record AuditFilter(Guid? ActorId = null, string? Category = null, DateOnly? From = null, DateOnly? To = null, int Page = 1);
public sealed record AuditRow(Guid Id, DateTimeOffset At, Guid ActorId, string Actor, string Category, string Action,
    string TargetType, Guid? TargetId, string? Target, string? Reason);
public sealed record AuditActor(Guid Id, string Username);

public interface IAuditRepository
{
    Task AddAsync(AuditLog entry, CancellationToken ct);
    Task<Page<AuditRow>> ListAsync(Guid? actorId, string? category, DateTimeOffset? from, DateTimeOffset? before, int page, CancellationToken ct);
    Task<IReadOnlyList<AuditActor>> ActorsAsync(CancellationToken ct);
}

public sealed class AuditService(IAuditRepository repository, TimeProvider clock)
{
    /// <summary>Must run inside the transaction of the action being recorded.</summary>
    public Task RecordAsync(Guid actorId, string category, string action, string targetType, Guid? targetId,
        string? reason, CancellationToken ct)
    {
        reason = string.IsNullOrWhiteSpace(reason) ? null : reason.Trim();
        return repository.AddAsync(new AuditLog
        {
            At = clock.GetUtcNow(), ActorId = actorId, Category = category, Action = action, TargetType = targetType,
            TargetId = targetId, Reason = reason is { Length: > 1000 } ? reason[..1000] : reason
        }, ct);
    }

    public Task<Page<AuditRow>> ListAsync(AuditFilter filter, CancellationToken ct)
    {
        var (from, before) = VietnamTime.Filter(filter.From, filter.To);
        Page<AuditRow>.Offset(filter.Page);
        return repository.ListAsync(filter.ActorId, filter.Category, from, before, filter.Page, ct);
    }

    public Task<IReadOnlyList<AuditActor>> ActorsAsync(CancellationToken ct) => repository.ActorsAsync(ct);
}
