using Claims.Models.Enums;

namespace Claims.Models.Views;

/// <summary>Row of the <c>claim_financials</c> view: one per claim and reserve category.</summary>
public class ClaimFinancialSummary
{
    public Guid ClaimId { get; set; }
    public ReserveCategory Category { get; set; }
    public required string Currency { get; set; }
    public decimal ApprovedReserve { get; set; }
    public decimal PendingReserve { get; set; }
    public decimal Paid { get; set; }
    public decimal Outstanding { get; set; }
}
