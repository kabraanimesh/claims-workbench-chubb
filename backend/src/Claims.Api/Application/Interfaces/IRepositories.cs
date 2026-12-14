using Claims.Models.Entities;

namespace Claims.Api.Application.Interfaces;

// Write-side ports. Implementations live in Claims.Api.Infrastructure; services never see EF Core.

public interface IUserRepository
{
    /// <summary>Active or inactive user with market and supervisor, not tracked.</summary>
    Task<User?> GetByUsernameAsync(string username, CancellationToken cancellationToken);

    Task<User?> GetByIdAsync(Guid id, CancellationToken cancellationToken);
}

public interface IDocumentRepository
{
    Task<Document?> GetAsync(Guid id, CancellationToken cancellationToken);

    Task<Document?> FindByIdempotencyKeyAsync(string idempotencyKey, CancellationToken cancellationToken);

    void Add(Document document);
}

/// <summary>Who may see and work a claim — enough to authorise without loading the aggregate.</summary>
public sealed record ClaimAccessInfo(Guid ClaimId, string MarketCode, Guid AssignedAdjusterId, Guid? SupervisorId);

public interface IClaimRepository
{
    Task<ClaimAccessInfo?> GetAccessInfoAsync(Guid id, CancellationToken cancellationToken);

    /// <summary>Read-only claim with policy, parties, loss, items, reserve ledger, payments and repair assignments.</summary>
    Task<Claim?> GetDetailAsync(Guid id, CancellationToken cancellationToken);

    /// <summary>Tracked claim with its reserve ledger, payments and assigned adjuster, for state changes.</summary>
    Task<Claim?> GetForUpdateAsync(Guid id, CancellationToken cancellationToken);

    Task<Guid?> FindClaimIdForReserveAsync(Guid reserveTransactionId, CancellationToken cancellationToken);

    void AddNote(ClaimNote note);

    /// <summary>Appends a ledger row and bumps the claim's version, so the If-Match check covers the claim's reserves too.</summary>
    void AddReserveChange(Claim claim, ReserveTransaction change);
}
