using Claims.Api.Application.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace Claims.Api.Infrastructure.Persistence.Queries;

internal sealed class TimelineQueries(ClaimsDbContext db) : ITimelineQueries
{
    public async Task<IReadOnlyList<TimelineRow>> GetAsync(Guid claimId, TimelineCursor? before, int take, CancellationToken cancellationToken)
    {
        var query =
            from a in db.AuditLog.AsNoTracking()
            where a.ClaimId == claimId
            join u in db.Users on a.ActorId equals (Guid?)u.Id into actors
            from u in actors.DefaultIfEmpty()
            select new { Entry = a, ActorName = u != null ? u.DisplayName : null };

        if (before is not null)
        {
            // Keyset paging on (occurred_at, id): stable even when rows share a timestamp.
            var at = before.OccurredAt;
            var id = before.Id;
            query = query.Where(x => x.Entry.OccurredAt < at || (x.Entry.OccurredAt == at && x.Entry.Id < id));
        }

        var rows = await query
            .OrderByDescending(x => x.Entry.OccurredAt)
            .ThenByDescending(x => x.Entry.Id)
            .Take(take)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        return rows.Select(x => new TimelineRow(
            x.Entry.Id, x.Entry.OccurredAt, x.Entry.ActorId, x.ActorName, x.Entry.ActorRole, x.Entry.Action,
            x.Entry.EntityType, x.Entry.EntityId, x.Entry.Reason, x.Entry.Before, x.Entry.After)).ToList();
    }
}
