using Claims.Api.Domain.Rules;
using Claims.Models.Enums;

namespace Claims.UnitTests.Domain;

public class ClaimStateMachineTests
{
    private static TransitionContext Ctx(
        ClaimStatus status,
        PendingWith pendingWith = PendingWith.Adjuster,
        decimal approvedReserve = 1000m,
        bool hasPendingReserve = false,
        decimal outstanding = 0m) =>
        new(status, pendingWith, approvedReserve, hasPendingReserve, outstanding);

    public static TheoryData<ClaimStatus, ClaimStatus, string?> AllowedTransitions => new()
    {
        { ClaimStatus.Registered, ClaimStatus.InReview, null },
        { ClaimStatus.InReview, ClaimStatus.AwaitingInfo, "Need repair estimate" },
        { ClaimStatus.AwaitingInfo, ClaimStatus.InReview, null },
        { ClaimStatus.InReview, ClaimStatus.Approved, null },
        { ClaimStatus.InReview, ClaimStatus.Declined, "Not covered" },
        { ClaimStatus.Approved, ClaimStatus.Settled, null },
        { ClaimStatus.Settled, ClaimStatus.Closed, null },
        { ClaimStatus.Declined, ClaimStatus.Closed, null },
        { ClaimStatus.Closed, ClaimStatus.InReview, "New evidence" },
    };

    [Theory]
    [MemberData(nameof(AllowedTransitions))]
    public void Allowed_transitions_succeed(ClaimStatus from, ClaimStatus to, string? reason)
    {
        var (outcome, error) = ClaimStateMachine.Evaluate(Ctx(from), to, reason);

        Assert.Null(error);
        Assert.Equal(to, outcome!.NewStatus);
    }

    [Theory]
    [InlineData(ClaimStatus.Registered, ClaimStatus.Approved)]
    [InlineData(ClaimStatus.Registered, ClaimStatus.Closed)]
    [InlineData(ClaimStatus.InReview, ClaimStatus.Settled)]
    [InlineData(ClaimStatus.Approved, ClaimStatus.Declined)]
    [InlineData(ClaimStatus.Closed, ClaimStatus.Approved)]
    [InlineData(ClaimStatus.AwaitingInfo, ClaimStatus.Approved)]
    [InlineData(ClaimStatus.InReview, ClaimStatus.InReview)]
    public void Undefined_transitions_are_rejected(ClaimStatus from, ClaimStatus to)
    {
        var (outcome, error) = ClaimStateMachine.Evaluate(Ctx(from), to, "reason");

        Assert.Null(outcome);
        Assert.Equal("claim.transition.not_allowed", error!.Code);
    }

    [Theory]
    [InlineData(ClaimStatus.InReview, ClaimStatus.AwaitingInfo)]
    [InlineData(ClaimStatus.InReview, ClaimStatus.Declined)]
    [InlineData(ClaimStatus.Closed, ClaimStatus.InReview)]
    public void Reason_is_required_where_defined(ClaimStatus from, ClaimStatus to)
    {
        var (_, error) = ClaimStateMachine.Evaluate(Ctx(from), to, "   ");

        Assert.Equal("claim.transition.reason_required", error!.Code);
    }

    [Fact]
    public void Approve_requires_an_approved_reserve()
    {
        var (_, error) = ClaimStateMachine.Evaluate(Ctx(ClaimStatus.InReview, approvedReserve: 0), ClaimStatus.Approved, null);

        Assert.Equal("claim.approve.no_reserve", error!.Code);
    }

    [Fact]
    public void Approve_is_blocked_while_a_reserve_change_is_pending()
    {
        var (_, error) = ClaimStateMachine.Evaluate(Ctx(ClaimStatus.InReview, hasPendingReserve: true), ClaimStatus.Approved, null);

        Assert.Equal("claim.approve.pending_reserve", error!.Code);
    }

    [Fact]
    public void Close_requires_zero_outstanding()
    {
        var (_, error) = ClaimStateMachine.Evaluate(Ctx(ClaimStatus.Settled, outstanding: 250m), ClaimStatus.Closed, null);

        Assert.Equal("claim.close.outstanding", error!.Code);
    }

    [Fact]
    public void Nothing_moves_while_pending_with_supervisor()
    {
        var context = Ctx(ClaimStatus.InReview, pendingWith: PendingWith.Supervisor);

        var (_, error) = ClaimStateMachine.Evaluate(context, ClaimStatus.Declined, "reason");
        var available = ClaimStateMachine.GetAvailableTransitions(context);

        Assert.Equal("claim.pending_supervisor", error!.Code);
        Assert.All(available, t => Assert.False(t.IsAllowed));
    }

    [Theory]
    [InlineData(ClaimStatus.InReview, ClaimStatus.AwaitingInfo, PendingWith.Claimant)]
    [InlineData(ClaimStatus.AwaitingInfo, ClaimStatus.InReview, PendingWith.Adjuster)]
    [InlineData(ClaimStatus.Closed, ClaimStatus.InReview, PendingWith.Adjuster)]
    public void Pending_with_follows_the_new_status(ClaimStatus from, ClaimStatus to, PendingWith expected)
    {
        var (outcome, _) = ClaimStateMachine.Evaluate(Ctx(from), to, "reason");

        Assert.Equal(expected, outcome!.NewPendingWith);
    }

    [Fact]
    public void Available_transitions_explain_why_they_are_blocked()
    {
        var available = ClaimStateMachine.GetAvailableTransitions(Ctx(ClaimStatus.InReview, approvedReserve: 0));

        Assert.Equal([ClaimStatus.AwaitingInfo, ClaimStatus.Approved, ClaimStatus.Declined], available.Select(t => t.To).Order());
        var approve = available.Single(t => t.To == ClaimStatus.Approved);
        Assert.False(approve.IsAllowed);
        Assert.NotNull(approve.BlockedReason);
    }
}
