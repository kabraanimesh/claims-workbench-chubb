namespace Claims.Worker;

/// <summary>
/// Consumes outbox events: wakes on Postgres NOTIFY, falls back to polling, claims rows with
/// FOR UPDATE SKIP LOCKED and hands them to Application handlers. Implemented in phase 7; placeholder for now.
/// </summary>
public sealed partial class OutboxDispatcher(ILogger<OutboxDispatcher> logger) : BackgroundService
{
    private static readonly TimeSpan PollInterval = TimeSpan.FromSeconds(5);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        LogStarted(logger);
        using var timer = new PeriodicTimer(PollInterval);
        while (await timer.WaitForNextTickAsync(stoppingToken))
        {
            // Phase 7: claim and dispatch pending outbox messages.
        }
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Outbox dispatcher started (placeholder)")]
    private static partial void LogStarted(ILogger logger);
}
