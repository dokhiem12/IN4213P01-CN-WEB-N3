using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using StudentLabor.Infrastructure.Persistence;
namespace StudentLabor.Infrastructure.AI;

public sealed class AiUsage
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid RequestId { get; set; }
    public required string Model { get; set; }
    public required string Operation { get; set; }
    public required string Status { get; set; }
    public int? InputTokens { get; set; }
    public int? OutputTokens { get; set; }
    public long LatencyMs { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
}
public sealed class AiUsageWriter(IServiceScopeFactory scopes, ILogger<AiUsageWriter> logger)
{
    public async Task WriteAsync(AiUsage entry)
    {
        try
        {
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(3));
            using var scope = scopes.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<LaborDbContext>();
            db.Add(entry);
            await db.SaveChangesAsync(timeout.Token);
        }
        catch (Exception error) when (error is not OutOfMemoryException)
        {
            logger.LogWarning("AI usage persistence failed {RequestId} {ErrorType}", entry.RequestId, error.GetType().Name);
        }
    }
}
