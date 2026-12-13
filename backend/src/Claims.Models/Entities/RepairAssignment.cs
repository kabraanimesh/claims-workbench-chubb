using Claims.Models.Common;
using Claims.Models.Enums;

namespace Claims.Models.Entities;

public class RepairAssignment : IEntity, IAudited
{
    public Guid Id { get; set; } = Guid.CreateVersion7();
    public Guid ClaimId { get; set; }
    public Guid RepairerId { get; set; }
    public Repairer? Repairer { get; set; }
    public AssignmentStatus Status { get; set; } = AssignmentStatus.Assigned;
    public decimal? EstimateAmount { get; set; }
    public required string Currency { get; set; }
    public Guid AssignedById { get; set; }
    public DateTimeOffset AssignedAt { get; set; }

    Guid? IAudited.AuditClaimId => ClaimId;
}
