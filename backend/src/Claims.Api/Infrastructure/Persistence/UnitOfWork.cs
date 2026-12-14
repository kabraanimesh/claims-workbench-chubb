using Claims.Api.Application.Common;
using Claims.Api.Application.Interfaces;
using Claims.Api.Infrastructure.Outbox;
using Claims.Models.Entities;
using Microsoft.EntityFrameworkCore;

namespace Claims.Api.Infrastructure.Persistence;

/// <summary>
/// One SaveChanges = one transaction containing the business rows, the audit rows (interceptor) and any outbox
/// rows queued through <see cref="IOutbox"/>.
/// </summary>
internal sealed class UnitOfWork(ClaimsDbContext context) : IUnitOfWork
{
    public Task SaveChangesAsync(CancellationToken cancellationToken = default) => SaveAsync(null, cancellationToken);

    public Task SaveChangesAsync(AuditInfo audit, CancellationToken cancellationToken = default) => SaveAsync(audit, cancellationToken);

    private async Task SaveAsync(AuditInfo? audit, CancellationToken cancellationToken)
    {
        context.PendingAudit = audit;
        try
        {
            var queuedEvents = context.ChangeTracker.Entries<OutboxMessage>().Any(e => e.State == EntityState.Added);
            await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
            // After the commit, wake any listening worker. Only a hint: the worker also polls, so a lost NOTIFY just waits.
            if (queuedEvents) await OutboxSignal.TryNotifyAsync(context).ConfigureAwait(false);
        }
        catch (DbUpdateConcurrencyException ex)
        {
            throw new ConcurrencyConflictException("The record was modified by another user.", ex);
        }
        finally
        {
            context.PendingAudit = null;
        }
    }
}
