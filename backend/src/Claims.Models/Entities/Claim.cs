using Claims.Models.Common;
using Claims.Models.Enums;

namespace Claims.Models.Entities;

public class Claim : IEntity, IVersioned, IHasTimestamps, IAudited
{
    public Guid Id { get; set; } = Guid.CreateVersion7();
    public required string ClaimNumber { get; set; }

    /// <summary>Originating system and its reference — unique together, for idempotent future intake.</summary>
    public required string SourceSystem { get; set; }
    public required string ExternalReference { get; set; }

    public Guid PolicyId { get; set; }
    public Policy? Policy { get; set; }
    public required string MarketCode { get; set; }
    public LineOfBusiness LineOfBusiness { get; set; }
    public required string Currency { get; set; }

    public ClaimStatus Status { get; set; } = ClaimStatus.Registered;
    public PendingWith PendingWith { get; set; } = PendingWith.Adjuster;
    public ClaimPriority Priority { get; set; } = ClaimPriority.Normal;

    public Guid AssignedAdjusterId { get; set; }
    public User? AssignedAdjuster { get; set; }

    public DateTimeOffset ReportedAt { get; set; }
    public DateTimeOffset SlaDueAt { get; set; }
    public DateTimeOffset? ClosedAt { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
    public int Version { get; set; }

    public LossEvent? LossEvent { get; set; }
    public List<InsuredItem> InsuredItems { get; set; } = [];
    public List<ClaimParty> Parties { get; set; } = [];
    public List<ReserveTransaction> ReserveTransactions { get; set; } = [];
    public List<Payment> Payments { get; set; } = [];
    public List<Document> Documents { get; set; } = [];
    public List<ClaimNote> Notes { get; set; } = [];
    public List<RepairAssignment> RepairAssignments { get; set; } = [];
    public List<Message> Messages { get; set; } = [];

    Guid? IAudited.AuditClaimId => Id;
}
