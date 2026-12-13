using Claims.Api.Domain.Rules;
using Claims.Models.Entities;
using Claims.Models.Enums;

namespace Claims.UnitTests.Domain;

public class FinancialCalculatorTests
{
    private static ReserveTransaction Reserve(ReserveCategory category, decimal delta, ReserveStatus status = ReserveStatus.Approved) =>
        new() { Category = category, AmountDelta = delta, Status = status, Currency = "GBP", Reason = "test" };

    private static Payment Pay(ReserveCategory category, decimal amount) =>
        new() { Category = category, Amount = amount, Currency = "GBP", Payee = "Repairer", Reference = "P-1" };

    [Fact]
    public void Outstanding_is_approved_reserve_minus_payments_per_category()
    {
        var result = FinancialCalculator.Calculate(
            [
                Reserve(ReserveCategory.OwnDamage, 5_000m),
                Reserve(ReserveCategory.OwnDamage, 1_000m),
                Reserve(ReserveCategory.Expenses, 300m),
            ],
            [Pay(ReserveCategory.OwnDamage, 2_500m)]);

        var ownDamage = result.For(ReserveCategory.OwnDamage);
        Assert.Equal(6_000m, ownDamage.ApprovedReserve);
        Assert.Equal(2_500m, ownDamage.Paid);
        Assert.Equal(3_500m, ownDamage.Outstanding);
        Assert.Equal(3_800m, result.OutstandingTotal);
        Assert.Equal(6_300m, result.ApprovedReserveTotal);
    }

    [Fact]
    public void Pending_changes_are_reported_but_excluded_from_outstanding()
    {
        var result = FinancialCalculator.Calculate(
            [
                Reserve(ReserveCategory.OwnDamage, 5_000m),
                Reserve(ReserveCategory.OwnDamage, 20_000m, ReserveStatus.PendingApproval),
            ],
            []);

        var ownDamage = result.For(ReserveCategory.OwnDamage);
        Assert.Equal(5_000m, ownDamage.Outstanding);
        Assert.Equal(20_000m, ownDamage.PendingReserve);
        Assert.True(result.HasPendingReserve);
    }

    [Fact]
    public void Rejected_changes_are_ignored()
    {
        var result = FinancialCalculator.Calculate(
            [
                Reserve(ReserveCategory.OwnDamage, 5_000m),
                Reserve(ReserveCategory.OwnDamage, 50_000m, ReserveStatus.Rejected),
            ],
            []);

        Assert.Equal(5_000m, result.OutstandingTotal);
        Assert.False(result.HasPendingReserve);
    }

    [Fact]
    public void Empty_claim_has_zero_financials()
    {
        var result = FinancialCalculator.Calculate([], []);

        Assert.Empty(result.Categories);
        Assert.Equal(0m, result.OutstandingTotal);
    }
}
