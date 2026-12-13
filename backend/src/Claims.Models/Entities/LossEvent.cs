using Claims.Models.Common;
using Claims.Models.Enums;
using Claims.Models.Values;

namespace Claims.Models.Entities;

/// <summary>What happened. One per claim (shares the claim's key).</summary>
public class LossEvent : IAudited
{
    public Guid ClaimId { get; set; }
    public DateTimeOffset OccurredAt { get; set; }
    public LossCause Cause { get; set; }
    public Address Location { get; set; } = new();
    public required string Description { get; set; }
    public string? PoliceReportRef { get; set; }

    Guid? IAudited.AuditClaimId => ClaimId;
}
