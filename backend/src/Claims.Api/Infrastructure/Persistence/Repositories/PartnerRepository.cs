using Claims.Api.Application.Interfaces;
using Claims.Models.Entities;
using Claims.Models.Enums;
using Microsoft.EntityFrameworkCore;

namespace Claims.Api.Infrastructure.Persistence.Repositories;

internal sealed class PartnerRepository(ClaimsDbContext db) : IPartnerRepository
{
    public Task<ClaimPartnerInfo?> GetClaimInfoAsync(Guid claimId, CancellationToken cancellationToken) =>
        db.Claims.AsNoTracking()
            .Where(c => c.Id == claimId)
            .Select(c => new ClaimPartnerInfo(c.Id, c.LineOfBusiness, c.Status, c.MarketCode, c.Currency))
            .SingleOrDefaultAsync(cancellationToken);

    public async Task<IReadOnlyList<Repairer>> ListRepairersAsync(RepairerSpecialism? specialism, string? marketCode, CancellationToken cancellationToken) =>
        await db.Repairers.AsNoTracking()
            .Where(r => r.IsActive)
            .Where(r => marketCode == null || r.MarketCode == marketCode)
            .Where(r => specialism == null || r.Specialism == specialism || r.Specialism == RepairerSpecialism.Both)
            .OrderByDescending(r => r.Rating).ThenBy(r => r.Name)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

    public Task<Repairer?> GetRepairerAsync(Guid id, CancellationToken cancellationToken) =>
        db.Repairers.AsNoTracking().SingleOrDefaultAsync(r => r.Id == id, cancellationToken);

    public Task<RepairAssignment?> GetCurrentAssignmentAsync(Guid claimId, CancellationToken cancellationToken) =>
        db.RepairAssignments
            .Include(a => a.Repairer)
            .Where(a => a.ClaimId == claimId && a.Status != AssignmentStatus.Cancelled)
            .OrderByDescending(a => a.AssignedAt).ThenByDescending(a => a.Id)
            .FirstOrDefaultAsync(cancellationToken);

    // Added through the DbSets: client-generated keys would otherwise be mistaken for existing rows.
    public void AddAssignment(RepairAssignment assignment) => db.RepairAssignments.Add(assignment);

    public Task<Message?> GetMessageAsync(Guid id, CancellationToken cancellationToken) =>
        db.Messages
            .Include(m => m.DeliveryAttempts)
            .Include(m => m.Assignment!).ThenInclude(a => a.Repairer)
            .AsSplitQuery()
            .SingleOrDefaultAsync(m => m.Id == id, cancellationToken);

    public Task<Message?> FindMessageByIdempotencyKeyAsync(string idempotencyKey, CancellationToken cancellationToken) =>
        db.Messages.AsNoTracking()
            .Include(m => m.DeliveryAttempts)
            .Include(m => m.Assignment!).ThenInclude(a => a.Repairer)
            .AsSplitQuery()
            .SingleOrDefaultAsync(m => m.IdempotencyKey == idempotencyKey, cancellationToken);

    public void AddMessage(Message message) => db.Messages.Add(message);

    public void AddAttempt(MessageDeliveryAttempt attempt) => db.MessageDeliveryAttempts.Add(attempt);
}
