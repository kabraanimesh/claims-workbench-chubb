using Claims.Models.Enums;

namespace Claims.Api.Domain.Rules;

public sealed record ReserveChangeRequest(
    ReserveCategory Category,
    decimal CurrentCategoryReserve,
    decimal PaidForCategory,
    decimal NewAmount,
    decimal ApprovedTotalIncurred,
    decimal AuthorityLimit,
    bool HasPendingForCategory);

public sealed record ReserveDecision(decimal Delta, decimal ResultingTotalIncurred, bool RequiresApproval);

/// <summary>
/// Adjuster authority for reserve changes (ADR 0011). Increases that take the claim's total incurred above the
/// adjuster's limit need supervisor approval; reductions never do.
/// </summary>
public static class ReserveAuthorityPolicy
{
    public static (ReserveDecision? Decision, DomainError? Error) Evaluate(ReserveChangeRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (request.NewAmount < 0)
            return (null, new DomainError("reserve.negative", "A reserve cannot be negative."));
        if (request.HasPendingForCategory)
            return (null, new DomainError("reserve.pending_exists", $"A change to the {request.Category} reserve is already awaiting approval."));
        if (request.NewAmount < request.PaidForCategory)
            return (null, new DomainError("reserve.below_paid", $"The reserve cannot be lower than the amount already paid ({request.PaidForCategory:0.00})."));

        var delta = request.NewAmount - request.CurrentCategoryReserve;
        if (delta == 0)
            return (null, new DomainError("reserve.no_change", "The new amount is the same as the current reserve."));

        var resultingTotal = request.ApprovedTotalIncurred + delta;
        var requiresApproval = delta > 0 && resultingTotal > request.AuthorityLimit;
        return (new ReserveDecision(delta, resultingTotal, requiresApproval), null);
    }
}
