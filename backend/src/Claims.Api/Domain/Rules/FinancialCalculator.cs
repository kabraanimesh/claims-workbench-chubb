using Claims.Models.Entities;
using Claims.Models.Enums;

namespace Claims.Api.Domain.Rules;

public sealed record CategoryFinancials(ReserveCategory Category, decimal ApprovedReserve, decimal PendingReserve, decimal Paid)
{
    public decimal Outstanding => ApprovedReserve - Paid;
}

public sealed record ClaimFinancials(IReadOnlyList<CategoryFinancials> Categories)
{
    public decimal ApprovedReserveTotal => Categories.Sum(c => c.ApprovedReserve);
    public decimal PaidTotal => Categories.Sum(c => c.Paid);
    public decimal OutstandingTotal => Categories.Sum(c => c.Outstanding);
    public bool HasPendingReserve => Categories.Any(c => c.PendingReserve != 0);

    public CategoryFinancials For(ReserveCategory category) =>
        Categories.FirstOrDefault(c => c.Category == category) ?? new CategoryFinancials(category, 0, 0, 0);
}

/// <summary>
/// Outstanding liability from the reserve ledger: Σ approved deltas − Σ payments per category.
/// Pending changes are reported separately and excluded from outstanding; rejected rows are ignored.
/// </summary>
public static class FinancialCalculator
{
    public static ClaimFinancials Calculate(IEnumerable<ReserveTransaction> reserves, IEnumerable<Payment> payments)
    {
        var reserveList = reserves.ToList();
        var paymentList = payments.ToList();

        var categories = reserveList.Select(r => r.Category)
            .Concat(paymentList.Select(p => p.Category))
            .Distinct()
            .OrderBy(c => c)
            .Select(category => new CategoryFinancials(
                category,
                reserveList.Where(r => r.Category == category && r.Status == ReserveStatus.Approved).Sum(r => r.AmountDelta),
                reserveList.Where(r => r.Category == category && r.Status == ReserveStatus.PendingApproval).Sum(r => r.AmountDelta),
                paymentList.Where(p => p.Category == category).Sum(p => p.Amount)))
            .ToList();

        return new ClaimFinancials(categories);
    }
}
