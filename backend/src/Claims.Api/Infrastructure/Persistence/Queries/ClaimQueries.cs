using System.Linq.Expressions;
using Claims.Api.Application.Dtos.Claims;
using Claims.Api.Application.Interfaces;
using Claims.Api.Domain.Rules;
using Claims.Models.Enums;
using Microsoft.EntityFrameworkCore;

namespace Claims.Api.Infrastructure.Persistence.Queries;

/// <summary>Caseload grid: one filtered, sorted, paged SQL projection (plus one count and one tab-count query).</summary>
internal sealed class ClaimQueries(ClaimsDbContext db) : IClaimQueries
{
    public async Task<CaseloadResult> GetCaseloadAsync(CaseloadCriteria c, CancellationToken cancellationToken)
    {
        // Row-level scope: adjusters see their own caseload, supervisors their team's.
        var scoped = c.Role == UserRole.Supervisor
            ? db.Claims.AsNoTracking().Where(x => x.AssignedAdjuster!.SupervisorId == c.UserId)
            : db.Claims.AsNoTracking().Where(x => x.AssignedAdjusterId == c.UserId);

        // "My actions" means the claim is waiting on the caller's role.
        var actionParty = c.Role == UserRole.Supervisor ? PendingWith.Supervisor : PendingWith.Adjuster;

        var counts = await scoped
            .GroupBy(_ => 1)
            .Select(g => new CaseloadCounts(
                g.Count(x => x.PendingWith == actionParty && x.Status != ClaimStatus.Closed),
                g.Count(x => x.PendingWith != actionParty && x.Status != ClaimStatus.Closed),
                g.Count()))
            .SingleOrDefaultAsync(cancellationToken)
            .ConfigureAwait(false) ?? new CaseloadCounts(0, 0, 0);

        var query = c.View switch
        {
            CaseloadView.MyActions => scoped.Where(x => x.PendingWith == actionParty && x.Status != ClaimStatus.Closed),
            CaseloadView.WaitingOnOthers => scoped.Where(x => x.PendingWith != actionParty && x.Status != ClaimStatus.Closed),
            _ => scoped,
        };

        if (c.Statuses.Count > 0)
        {
            var statuses = c.Statuses.ToArray();
            query = query.Where(x => statuses.Contains(x.Status));
        }
        if (c.Priorities.Count > 0)
        {
            var priorities = c.Priorities.ToArray();
            query = query.Where(x => priorities.Contains(x.Priority));
        }
        if (c.LineOfBusiness is { } lob)
        {
            query = query.Where(x => x.LineOfBusiness == lob);
        }
        if (c.Sla is { } sla)
        {
            var now = c.Now;
            var soon = now + SlaPolicy.DueSoonWindow;
            query = query.Where(x => x.Status != ClaimStatus.Closed);
            query = sla switch
            {
                SlaState.Breached => query.Where(x => x.SlaDueAt < now),
                SlaState.DueSoon => query.Where(x => x.SlaDueAt >= now && x.SlaDueAt < soon),
                _ => query.Where(x => x.SlaDueAt >= soon),
            };
        }
        if (c.Search is { } search)
        {
            // Trigram GIN indexes back these ILIKE '%…%' searches.
            var pattern = "%" + EscapeLike(search) + "%";
            query = query.Where(x =>
                EF.Functions.ILike(x.ClaimNumber, pattern) ||
                EF.Functions.ILike(x.ExternalReference, pattern) ||
                EF.Functions.ILike(x.Policy!.PolicyNumber, pattern) ||
                EF.Functions.ILike(x.Policy!.Policyholder!.FullName, pattern));
        }

        var total = await query.CountAsync(cancellationToken).ConfigureAwait(false);

        var projected = query.Select(x => new
        {
            x.Id,
            x.ClaimNumber,
            PolicyholderName = x.Policy!.Policyholder!.FullName,
            x.Policy!.PolicyNumber,
            x.LineOfBusiness,
            LossCause = x.LossEvent != null ? (LossCause?)x.LossEvent.Cause : null,
            InsuredItem = x.InsuredItems.OrderBy(i => i.Id).Select(i => i.Description).FirstOrDefault(),
            x.Status,
            x.PendingWith,
            x.Priority,
            x.ReportedAt,
            x.SlaDueAt,
            x.UpdatedAt,
            x.Currency,
            Outstanding = db.ClaimFinancials.Where(f => f.ClaimId == x.Id).Sum(f => (decimal?)f.Outstanding) ?? 0m,
            HasPendingReserve = x.ReserveTransactions.Any(r => r.Status == ReserveStatus.PendingApproval),
            AdjusterName = x.AssignedAdjuster!.DisplayName,
            // Enums are stored as text; rank them so sorting follows meaning, not the alphabet.
            PriorityRank = x.Priority == ClaimPriority.Low ? 0 : x.Priority == ClaimPriority.Normal ? 1 : x.Priority == ClaimPriority.High ? 2 : 3,
            StatusRank = x.Status == ClaimStatus.Registered ? 0 : x.Status == ClaimStatus.InReview ? 1 : x.Status == ClaimStatus.AwaitingInfo ? 2
                : x.Status == ClaimStatus.Approved ? 3 : x.Status == ClaimStatus.Settled ? 4 : x.Status == ClaimStatus.Declined ? 5 : 6,
        });

        var desc = c.Direction == SortDirection.Desc;
        var ordered = c.SortBy switch
        {
            CaseloadSortField.Priority => Order(projected, x => x.PriorityRank, desc).ThenBy(x => x.SlaDueAt),
            CaseloadSortField.Status => Order(projected, x => x.StatusRank, desc).ThenBy(x => x.SlaDueAt),
            CaseloadSortField.ReportedAt => Order(projected, x => x.ReportedAt, desc),
            CaseloadSortField.UpdatedAt => Order(projected, x => x.UpdatedAt, desc),
            CaseloadSortField.ClaimNumber => Order(projected, x => x.ClaimNumber, desc),
            CaseloadSortField.Outstanding => Order(projected, x => x.Outstanding, desc),
            // Closed claims have no next action, so they go last whichever way the due date is sorted.
            _ => Order(projected.OrderBy(x => x.Status == ClaimStatus.Closed ? 1 : 0), x => x.SlaDueAt, desc),
        };

        var rows = await ordered
            .ThenBy(x => x.Id) // stable paging
            .Skip((c.Page - 1) * c.PageSize)
            .Take(c.PageSize)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        return new CaseloadResult(
            rows.Select(r => new CaseloadRow(
                r.Id, r.ClaimNumber, r.PolicyholderName, r.PolicyNumber, r.LineOfBusiness, r.LossCause, r.InsuredItem,
                r.Status, r.PendingWith, r.Priority, r.ReportedAt, r.SlaDueAt, r.UpdatedAt, r.Currency, r.Outstanding,
                r.HasPendingReserve, r.AdjusterName)).ToList(),
            total,
            counts);
    }

    public async Task<IReadOnlyList<NoteRow>> GetNotesAsync(Guid claimId, int take, CancellationToken cancellationToken) =>
        await db.ClaimNotes
            .AsNoTracking()
            .Where(n => n.ClaimId == claimId)
            .OrderByDescending(n => n.CreatedAt)
            .ThenByDescending(n => n.Id)
            .Take(take)
            .Select(n => new NoteRow(n.Id, n.ClaimId, n.Body, n.CreatedById, n.CreatedBy!.DisplayName, n.CreatedAt))
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

    public async Task<IReadOnlyList<MessageRow>> GetMessagesAsync(Guid claimId, int take, CancellationToken cancellationToken)
    {
        var messages = await db.Messages.AsNoTracking()
            .Include(m => m.DeliveryAttempts)
            .Include(m => m.Assignment!).ThenInclude(a => a.Repairer)
            .AsSplitQuery()
            .Where(m => m.ClaimId == claimId)
            .OrderBy(m => m.CreatedAt).ThenBy(m => m.Id)
            .Take(take)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        var creatorIds = messages.Where(m => m.CreatedById != null).Select(m => m.CreatedById!.Value).Distinct().ToList();
        var names = await db.Users.AsNoTracking()
            .Where(u => creatorIds.Contains(u.Id))
            .ToDictionaryAsync(u => u.Id, u => u.DisplayName, cancellationToken)
            .ConfigureAwait(false);

        return messages.Select(m => new MessageRow(
            m, m.CreatedById is { } by ? names.GetValueOrDefault(by) : null, m.Assignment?.Repairer?.Name)).ToList();
    }

    public async Task<IReadOnlyList<DocumentRow>> GetDocumentsAsync(Guid claimId, DocumentCategory? category, int take, CancellationToken cancellationToken) =>
        await (
            from d in db.Documents.AsNoTracking()
            where d.ClaimId == claimId && (category == null || d.Category == category)
            join uploader in db.Users on d.UploadedById equals uploader.Id
            orderby d.UploadedAt descending, d.Id descending
            select new DocumentRow(d.Id, d.ClaimId, d.Category, d.FileName, d.ContentType, d.SizeBytes, d.Sha256, d.Status,
                d.UploadedById, uploader.DisplayName, d.UploadedAt))
            .Take(take)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

    public async Task<IReadOnlyList<ReserveLedgerRow>> GetReserveLedgerAsync(Guid claimId, int take, CancellationToken cancellationToken) =>
        await (
            from r in db.ReserveTransactions.AsNoTracking()
            where r.ClaimId == claimId
            join requester in db.Users on r.RequestedById equals requester.Id
            join decider in db.Users on r.DecidedById equals (Guid?)decider.Id into deciders
            from decider in deciders.DefaultIfEmpty()
            orderby r.RequestedAt descending, r.Id descending
            select new ReserveLedgerRow(
                r.Id, r.Category, r.AmountDelta, r.ResultingAmount, r.Currency, r.Status, r.Reason,
                r.RequestedById, requester.DisplayName, r.RequestedAt,
                r.DecidedById, decider == null ? null : decider.DisplayName, r.DecidedAt, r.DecisionNote))
            .Take(take)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

    private static IOrderedQueryable<T> Order<T, TKey>(IQueryable<T> source, Expression<Func<T, TKey>> key, bool descending) =>
        descending ? source.OrderByDescending(key) : source.OrderBy(key);

    private static IOrderedQueryable<T> Order<T, TKey>(IOrderedQueryable<T> source, Expression<Func<T, TKey>> key, bool descending) =>
        descending ? source.ThenByDescending(key) : source.ThenBy(key);

    private static string EscapeLike(string value) =>
        value.Replace("\\", "\\\\", StringComparison.Ordinal)
             .Replace("%", "\\%", StringComparison.Ordinal)
             .Replace("_", "\\_", StringComparison.Ordinal);
}
