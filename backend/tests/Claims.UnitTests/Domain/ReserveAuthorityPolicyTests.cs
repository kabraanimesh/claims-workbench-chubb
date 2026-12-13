using Claims.Api.Domain.Rules;
using Claims.Models.Enums;

namespace Claims.UnitTests.Domain;

public class ReserveAuthorityPolicyTests
{
    private static ReserveChangeRequest Request(
        decimal current = 2_000m,
        decimal newAmount = 3_000m,
        decimal paid = 0m,
        decimal approvedTotal = 2_000m,
        decimal limit = 10_000m,
        bool pending = false) =>
        new(ReserveCategory.OwnDamage, current, paid, newAmount, approvedTotal, limit, pending);

    [Fact]
    public void Increase_within_authority_is_approved_directly()
    {
        var (decision, error) = ReserveAuthorityPolicy.Evaluate(Request());

        Assert.Null(error);
        Assert.Equal(1_000m, decision!.Delta);
        Assert.False(decision.RequiresApproval);
    }

    [Fact]
    public void Resulting_total_exactly_at_the_limit_does_not_need_approval()
    {
        var (decision, _) = ReserveAuthorityPolicy.Evaluate(Request(newAmount: 10_000m, approvedTotal: 2_000m, limit: 10_000m));

        Assert.Equal(10_000m, decision!.ResultingTotalIncurred);
        Assert.False(decision.RequiresApproval);
    }

    [Fact]
    public void Resulting_total_over_the_limit_needs_supervisor_approval()
    {
        var (decision, _) = ReserveAuthorityPolicy.Evaluate(Request(newAmount: 10_000.01m, limit: 10_000m));

        Assert.True(decision!.RequiresApproval);
    }

    [Fact]
    public void Limit_applies_to_the_whole_claim_not_just_the_category()
    {
        // Other categories already hold 9,000; raising this one by 1,500 breaches a 10,000 limit.
        var (decision, _) = ReserveAuthorityPolicy.Evaluate(Request(current: 1_000m, newAmount: 2_500m, approvedTotal: 9_000m));

        Assert.Equal(10_500m, decision!.ResultingTotalIncurred);
        Assert.True(decision.RequiresApproval);
    }

    [Fact]
    public void Reductions_never_need_approval_even_above_the_limit()
    {
        var (decision, _) = ReserveAuthorityPolicy.Evaluate(Request(current: 20_000m, newAmount: 15_000m, approvedTotal: 20_000m));

        Assert.Equal(-5_000m, decision!.Delta);
        Assert.False(decision.RequiresApproval);
    }

    [Theory]
    [InlineData(-1, 0, false, "reserve.negative")]
    [InlineData(500, 800, false, "reserve.below_paid")]
    [InlineData(2_000, 0, false, "reserve.no_change")]
    [InlineData(5_000, 0, true, "reserve.pending_exists")]
    public void Invalid_changes_are_rejected(decimal newAmount, decimal paid, bool pending, string expectedCode)
    {
        var (decision, error) = ReserveAuthorityPolicy.Evaluate(Request(newAmount: newAmount, paid: paid, pending: pending));

        Assert.Null(decision);
        Assert.Equal(expectedCode, error!.Code);
    }
}
