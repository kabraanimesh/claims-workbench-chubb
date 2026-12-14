using Claims.Api.Infrastructure.Persistence;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Npgsql;

namespace Claims.Api.Infrastructure.Outbox;

/// <summary>
/// The worker's loop: drain due outbox rows, then wait for a NOTIFY or the poll interval, whichever comes first.
/// NOTIFY only shortens the wait; correctness comes from polling the table (ADR 0006).
/// </summary>
public sealed partial class OutboxDispatcher(
    OutboxProcessor processor,
    OutboxOptions options,
    IConfiguration configuration,
    ILogger<OutboxDispatcher> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        LogStarted(logger, processor.WorkerId);
        NpgsqlConnection? listener = null;
        try
        {
            while (!stoppingToken.IsCancellationRequested)
            {
                try
                {
                    while (await processor.ProcessBatchAsync(stoppingToken).ConfigureAwait(false) > 0)
                    {
                        // keep draining while there is work
                    }
                }
                catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
                {
                    break;
                }
#pragma warning disable CA1031 // The database may be briefly unavailable; keep the worker alive and try again.
                catch (Exception ex)
#pragma warning restore CA1031
                {
                    LogBatchFailed(logger, ex);
                }

                listener = await EnsureListenerAsync(listener, stoppingToken).ConfigureAwait(false);
                await WaitForWorkAsync(listener, stoppingToken).ConfigureAwait(false);
            }
        }
        finally
        {
            if (listener is not null) await listener.DisposeAsync().ConfigureAwait(false);
        }
    }

    private async Task<NpgsqlConnection?> EnsureListenerAsync(NpgsqlConnection? listener, CancellationToken stoppingToken)
    {
        if (listener is { State: System.Data.ConnectionState.Open }) return listener;
        if (listener is not null) await listener.DisposeAsync().ConfigureAwait(false);
        try
        {
            var connection = new NpgsqlConnection(configuration.GetConnectionString(ClaimsDbContextOptions.ConnectionStringName));
            await connection.OpenAsync(stoppingToken).ConfigureAwait(false);
            await using var listen = new NpgsqlCommand($"LISTEN {OutboxSignal.Channel}", connection);
            await listen.ExecuteNonQueryAsync(stoppingToken).ConfigureAwait(false);
            return connection;
        }
        catch (Exception ex) when (ex is NpgsqlException or System.Net.Sockets.SocketException or TimeoutException)
        {
            LogListenFailed(logger, ex);
            return null;
        }
    }

    private async Task WaitForWorkAsync(NpgsqlConnection? listener, CancellationToken stoppingToken)
    {
        try
        {
            if (listener is null)
            {
                await Task.Delay(options.PollInterval, stoppingToken).ConfigureAwait(false);
                return;
            }
            // Returns early on a notification; false after the timeout.
            await listener.WaitAsync((int)options.PollInterval.TotalMilliseconds, stoppingToken).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
        }
        catch (Exception ex) when (ex is NpgsqlException or System.IO.IOException)
        {
            LogListenFailed(logger, ex); // reconnects on the next loop
        }
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Outbox dispatcher {WorkerId} started")]
    private static partial void LogStarted(ILogger logger, string workerId);

    [LoggerMessage(Level = LogLevel.Error, Message = "Outbox batch failed; retrying after the poll interval")]
    private static partial void LogBatchFailed(ILogger logger, Exception exception);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Outbox LISTEN connection unavailable; polling only until it reconnects")]
    private static partial void LogListenFailed(ILogger logger, Exception exception);
}
