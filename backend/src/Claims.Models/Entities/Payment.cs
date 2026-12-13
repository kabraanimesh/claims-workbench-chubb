using Claims.Models.Common;
using Claims.Models.Enums;

namespace Claims.Models.Entities;

/// <summary>Payment against a reserve category. Seeded only in this phase (payments processing is out of scope).</summary>
public class Payment : IEntity
{
    public Guid Id { get; set; } = Guid.CreateVersion7();
    public Guid ClaimId { get; set; }
    public ReserveCategory Category { get; set; }
    public decimal Amount { get; set; }
    public required string Currency { get; set; }
    public required string Payee { get; set; }
    public DateTimeOffset PaidAt { get; set; }
    public required string Reference { get; set; }
}
