namespace Claims.Api.Application.Interfaces;

/// <summary>Business intent recorded on the audit rows written by a save (e.g. "ClaimStatusChanged" + reason).</summary>
/// <param name="Details">Extra facts copied into the audit row of each entity added in this save (for example a repairer's
/// name next to its id), so the timeline can describe the change without joining.</param>
public sealed record AuditInfo(string Action, string? Reason = null, IReadOnlyDictionary<string, object?>? Details = null);

/// <summary>
/// Commits all changes of a use case in one transaction: business rows, their audit rows and any outbox rows.
/// Throws <see cref="Common.ConcurrencyConflictException"/> when a version check fails.
/// </summary>
public interface IUnitOfWork
{
    Task SaveChangesAsync(CancellationToken cancellationToken = default);
    Task SaveChangesAsync(AuditInfo audit, CancellationToken cancellationToken = default);
}
