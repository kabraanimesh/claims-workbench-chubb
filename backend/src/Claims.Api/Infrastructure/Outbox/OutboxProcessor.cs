using System.Data.Common;
using Claims.Api.Application.Interfaces;
using Claims.Api.Infrastructure.Common;
using Claims.Api.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Npgsql;
using NpgsqlTypes;

namespace Claims.Api.Infrastructure.Outbox;

public sealed class OutboxOptions
{
    public const string SectionName = "Outbox";

    public int BatchSize { get; set; } = 20;

    /// <summary>How long a claimed row is reserved; a worker that dies mid-batch frees its rows after this.</summary>
    public TimeSpan Lease { get; set; } = TimeSpan.FromMinutes(2);

    /// <summary>Fallback when no NOTIFY arrives (lost, or the listener is reconnecting).</summary>
    public TimeSpan PollInterval { get; set; } = TimeSpan.FromSeconds(5);

    /// <summary>A handler that keeps throwing is retried this many times, then the row is parked with its error.</summary>
    public int MaxHandlerFailures { get; set; } = 10;
}

/// <summary>
/// Claims due outbox rows with <c>FOR UPDATE SKIP LOCKED</c> and a lease, runs the handler for each in its own scope and
/// records the outcome. Any number of workers can run this at once: a row is only ever claimed by one of them, and a
/// result is only written by the worker that still holds the lease.
/// </summary>
public sealed partial class OutboxProcessor(
    IServiceScopeFactory scopes,
    OutboxOptions options,
    IClock clock,
    ILogger<OutboxProcessor> logger)
{
    public string WorkerId { get; } = $"{Environment.MachineName}-{Environment.ProcessId}-{Guid.NewGuid():N}";

    private sealed record ClaimedRow(Guid Id, string Type, string Payload, int Attempts, string? CorrelationId);

    /// <summary>Processes one batch; returns how many rows it claimed (0 = nothing due).</summary>
    public async Task<int> ProcessBatchAsync(CancellationToken cancellationToken)
    {
        var rows = await ClaimAsync(cancellationToken).ConfigureAwait(false);
        foreach (var row in rows)
        {
            await ProcessAsync(row, cancellationToken).ConfigureAwait(false);
        }
        return rows.Count;
    }

    private async Task<List<ClaimedRow>> ClaimAsync(CancellationToken cancellationToken)
    {
        await using var scope = scopes.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<ClaimsDbContext>();
        var connection = db.Database.GetDbConnection();
        await db.Database.OpenConnectionAsync(cancellationToken).ConfigureAwait(false);

        await using var command = connection.CreateCommand();
        // One statement: pick due, unleased rows without waiting on rows another worker is claiming, and lease them.
        command.CommandText = """
            UPDATE outbox_messages AS o
               SET locked_by = @worker, locked_until = @now + @lease
             WHERE o.id IN (
                   SELECT id FROM outbox_messages
                    WHERE processed_at IS NULL
                      AND available_at <= @now
                      AND (locked_until IS NULL OR locked_until < @now)
                    ORDER BY available_at
                    LIMIT @batch
                    FOR UPDATE SKIP LOCKED)
            RETURNING o.id, o.type, o.payload::text, o.attempts, o.correlation_id
            """;
        AddParameter(command, "worker", WorkerId);
        AddParameter(command, "now", clock.UtcNow);
        AddParameter(command, "lease", options.Lease);
        AddParameter(command, "batch", options.BatchSize);

        var rows = new List<ClaimedRow>();
        await using var reader = await command.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
        while (await reader.ReadAsync(cancellationToken).ConfigureAwait(false))
        {
            rows.Add(new ClaimedRow(reader.GetGuid(0), reader.GetString(1), reader.GetString(2), reader.GetInt32(3),
                await reader.IsDBNullAsync(4, cancellationToken).ConfigureAwait(false) ? null : reader.GetString(4)));
        }
        return rows;
    }

    private async Task ProcessAsync(ClaimedRow row, CancellationToken cancellationToken)
    {
        await using var scope = scopes.CreateAsyncScope();
        if (scope.ServiceProvider.GetService<IRequestContext>() is SystemRequestContext system && row.CorrelationId is { } correlation)
        {
            system.CorrelationId = correlation;
        }

        var handler = scope.ServiceProvider.GetServices<IOutboxHandler>().FirstOrDefault(h => h.EventType == row.Type);
        if (handler is null)
        {
            // Events nobody consumes yet (e.g. ClaimStatusChanged before notifications exist) are marked done.
            LogNoHandler(logger, row.Type, row.Id);
            await CompleteAsync(row, processed: true, availableAt: null, error: null).ConfigureAwait(false);
            return;
        }

        try
        {
            var outcome = await handler.HandleAsync(row.Payload, cancellationToken).ConfigureAwait(false);
            await CompleteAsync(row, processed: outcome.RetryAt is null, availableAt: outcome.RetryAt, error: null).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw; // shutting down: the lease runs out and another run picks the row up
        }
#pragma warning disable CA1031 // One bad event must not stop the batch; the error is kept on the row.
        catch (Exception ex)
#pragma warning restore CA1031
        {
            var failures = row.Attempts + 1;
            var giveUp = failures >= options.MaxHandlerFailures;
            LogHandlerFailed(logger, ex, row.Type, row.Id, failures, giveUp);
            var retryAt = clock.UtcNow + TimeSpan.FromSeconds(Math.Min(300, 5 * Math.Pow(2, failures - 1)));
            await CompleteAsync(row, processed: giveUp, availableAt: giveUp ? null : retryAt, error: ex.Message).ConfigureAwait(false);
        }
    }

    /// <summary>Records the outcome, fenced on the lease: if it expired and someone else took the row, this writes nothing.</summary>
    private async Task CompleteAsync(ClaimedRow row, bool processed, DateTimeOffset? availableAt, string? error)
    {
        await using var scope = scopes.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<ClaimsDbContext>();
        var now = clock.UtcNow;
        var truncated = error is { Length: > 2000 } ? error[..2000] : error;
        var connection = db.Database.GetDbConnection();
        await db.Database.OpenConnectionAsync(CancellationToken.None).ConfigureAwait(false);
        await using var command = connection.CreateCommand();
        command.CommandText = """
            UPDATE outbox_messages
               SET processed_at = CASE WHEN @processed THEN @now ELSE NULL END,
                   available_at = COALESCE(@available_at, available_at),
                   attempts = attempts + 1,
                   last_error = @error,
                   locked_by = NULL,
                   locked_until = NULL
             WHERE id = @id AND locked_by = @worker
            """;
        command.Parameters.Add(new NpgsqlParameter("processed", NpgsqlDbType.Boolean) { Value = processed });
        command.Parameters.Add(new NpgsqlParameter("now", NpgsqlDbType.TimestampTz) { Value = now });
        command.Parameters.Add(new NpgsqlParameter("available_at", NpgsqlDbType.TimestampTz) { Value = availableAt is { } at ? at : DBNull.Value });
        command.Parameters.Add(new NpgsqlParameter("error", NpgsqlDbType.Text) { Value = truncated is null ? DBNull.Value : truncated });
        command.Parameters.Add(new NpgsqlParameter("id", NpgsqlDbType.Uuid) { Value = row.Id });
        command.Parameters.Add(new NpgsqlParameter("worker", NpgsqlDbType.Text) { Value = WorkerId });
        await command.ExecuteNonQueryAsync(CancellationToken.None).ConfigureAwait(false);
    }

    private static void AddParameter(DbCommand command, string name, object value)
    {
        var parameter = command.CreateParameter();
        parameter.ParameterName = name;
        parameter.Value = value;
        command.Parameters.Add(parameter);
    }

    [LoggerMessage(Level = LogLevel.Debug, Message = "No handler for outbox event {Type} {Id}; marked processed")]
    private static partial void LogNoHandler(ILogger logger, string type, Guid id);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Outbox handler for {Type} {Id} failed (failure {Failures}, giving up: {GiveUp})")]
    private static partial void LogHandlerFailed(ILogger logger, Exception exception, string type, Guid id, int failures, bool giveUp);
}
