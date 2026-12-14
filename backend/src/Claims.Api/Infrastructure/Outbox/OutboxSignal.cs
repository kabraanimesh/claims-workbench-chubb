using Claims.Api.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Claims.Api.Infrastructure.Outbox;

/// <summary>The Postgres channel the worker LISTENs on to pick up new outbox rows without waiting for its next poll.</summary>
internal static class OutboxSignal
{
    public const string Channel = "outbox";

    /// <summary>
    /// Sent after the commit. Failure is ignored: the change is already saved, and the worker's poll finds the row anyway,
    /// so a lost wake-up costs seconds, never the event.
    /// </summary>
    public static async Task TryNotifyAsync(ClaimsDbContext context)
    {
        try
        {
            await context.Database.ExecuteSqlRawAsync($"NOTIFY {Channel}", CancellationToken.None).ConfigureAwait(false);
        }
#pragma warning disable CA1031 // A failed wake-up must not fail a request whose change has already committed.
        catch (Exception)
#pragma warning restore CA1031
        {
        }
    }
}
