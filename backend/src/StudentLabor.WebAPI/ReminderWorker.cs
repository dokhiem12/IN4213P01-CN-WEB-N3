using StudentLabor.Application.Features.Reminders;

namespace StudentLabor.WebAPI;

/// <summary>Checks on start-up and then periodically, so a reminder missed while the server was down is sent late.</summary>
public sealed class ReminderWorker(IServiceScopeFactory scopes, IConfiguration configuration,
    ILogger<ReminderWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var minutes = Math.Clamp(configuration.GetValue<int?>("Reminders:IntervalMinutes") ?? 5, 1, 60);
        using var timer = new PeriodicTimer(TimeSpan.FromMinutes(minutes));
        try
        {
            do
            {
                try
                {
                    using var scope = scopes.CreateScope();
                    await scope.ServiceProvider.GetRequiredService<ReminderService>().SendDueAsync(stoppingToken);
                }
                catch (Exception error) when (error is not OperationCanceledException)
                {
                    logger.LogError("Reminder run failed: {ErrorType}", error.GetType().Name);
                }
            } while (await timer.WaitForNextTickAsync(stoppingToken));
        }
        catch (OperationCanceledException) { }
    }
}
