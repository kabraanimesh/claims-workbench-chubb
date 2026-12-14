using Claims.Api.Application.Interfaces;
using Claims.Models.Entities;
using Microsoft.EntityFrameworkCore;

namespace Claims.Api.Infrastructure.Persistence.Repositories;

internal sealed class ClaimRepository(ClaimsDbContext db) : IClaimRepository
{
    public Task<ClaimAccessInfo?> GetAccessInfoAsync(Guid id, CancellationToken cancellationToken) =>
        db.Claims.AsNoTracking()
            .Where(c => c.Id == id)
            .Select(c => new ClaimAccessInfo(c.Id, c.MarketCode, c.AssignedAdjusterId, c.AssignedAdjuster!.SupervisorId))
            .SingleOrDefaultAsync(cancellationToken);

    public Task<Claim?> GetDetailAsync(Guid id, CancellationToken cancellationToken) =>
        db.Claims.AsNoTracking().AsSplitQuery()
            .Include(c => c.Policy!).ThenInclude(p => p.Policyholder)
            .Include(c => c.AssignedAdjuster)
            .Include(c => c.LossEvent)
            .Include(c => c.InsuredItems)
            .Include(c => c.Parties)
            .Include(c => c.ReserveTransactions)
            .Include(c => c.Payments)
            .Include(c => c.RepairAssignments).ThenInclude(a => a.Repairer)
            .SingleOrDefaultAsync(c => c.Id == id, cancellationToken);

    public Task<Claim?> GetForUpdateAsync(Guid id, CancellationToken cancellationToken) =>
        db.Claims.AsSplitQuery()
            .Include(c => c.AssignedAdjuster)
            .Include(c => c.ReserveTransactions)
            .Include(c => c.Payments)
            .SingleOrDefaultAsync(c => c.Id == id, cancellationToken);

    public Task<Guid?> FindClaimIdForReserveAsync(Guid reserveTransactionId, CancellationToken cancellationToken) =>
        db.ReserveTransactions.AsNoTracking()
            .Where(r => r.Id == reserveTransactionId)
            .Select(r => (Guid?)r.ClaimId)
            .SingleOrDefaultAsync(cancellationToken);

    // Added through the DbSet: client-generated keys would otherwise be mistaken for existing rows.
    public void AddNote(ClaimNote note) => db.ClaimNotes.Add(note);

    public void AddReserveChange(Claim claim, ReserveTransaction change)
    {
        db.ReserveTransactions.Add(change);
        // A change within authority leaves the claim row itself untouched; mark it so its version still moves on.
        db.Entry(claim).Property(c => c.Version).IsModified = true;
    }
}
