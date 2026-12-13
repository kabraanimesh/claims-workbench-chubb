using Claims.Models.Common;
using Claims.Models.Enums;

namespace Claims.Models.Entities;

/// <summary>
/// Append-only reserve ledger row (ADR 0011). Outstanding = Σ approved deltas − Σ payments, never stored.
/// </summary>
public class ReserveTransaction : IEntity, IAudited
{
    public Guid Id { get; set; } = Guid.CreateVersion7();
    public Guid ClaimId { get; set; }
    public ReserveCategory Category { get; set; }
    /// <summary>Change applied by this row.</summary>
    public decimal AmountDelta { get; set; }
    /// <summary>Category reserve after this row (as requested).</summary>
    public decimal ResultingAmount { get; set; }
    public required string Currency { get; set; }
    public required string Reason { get; set; }
    public ReserveStatus Status { get; set; }
    public Guid RequestedById { get; set; }
    public DateTimeOffset RequestedAt { get; set; }
    public Guid? DecidedById { get; set; }
    public DateTimeOffset? DecidedAt { get; set; }
    public string? DecisionNote { get; set; }

    Guid? IAudited.AuditClaimId => ClaimId;
}
