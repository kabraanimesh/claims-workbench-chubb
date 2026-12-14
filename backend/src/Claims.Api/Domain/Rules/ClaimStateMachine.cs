using Claims.Models.Enums;

namespace Claims.Api.Domain.Rules;

/// <summary>Facts the state machine needs to evaluate guards. Built by the application service.</summary>
public sealed record TransitionContext(
    ClaimStatus Status,
    PendingWith PendingWith,
    decimal ApprovedReserveTotal,
    bool HasPendingReserve,
    decimal OutstandingTotal);

/// <summary>A transition available from the current status, with the reason it is blocked (if it is).</summary>
public sealed record AvailableTransition(ClaimStatus To, string Label, bool RequiresReason, bool IsAllowed, string? BlockedReason);

public sealed record TransitionOutcome(ClaimStatus NewStatus, PendingWith NewPendingWith);

/// <summary>
/// Claim lifecycle (DESIGN §3.1). The backend owns these rules; the UI renders <see cref="GetAvailableTransitions"/>.
/// </summary>
public static class ClaimStateMachine
{
    private sealed record Definition(string Label, bool RequiresReason, Func<TransitionContext, DomainError?> Guard);

    private static DomainError? None => null;

    private static readonly Dictionary<(ClaimStatus From, ClaimStatus To), Definition> Transitions = new()
    {
        [(ClaimStatus.Registered, ClaimStatus.InReview)] = new("Start review", false, _ => None),
        [(ClaimStatus.InReview, ClaimStatus.AwaitingInfo)] = new("Request information", true, _ => None),
        [(ClaimStatus.AwaitingInfo, ClaimStatus.InReview)] = new("Information received", false, _ => None),
        [(ClaimStatus.InReview, ClaimStatus.Approved)] = new("Approve claim", false, ApproveGuard),
        [(ClaimStatus.InReview, ClaimStatus.Declined)] = new("Decline claim", true, _ => None),
        [(ClaimStatus.Approved, ClaimStatus.Settled)] = new("Mark settled", false, _ => None),
        [(ClaimStatus.Settled, ClaimStatus.Closed)] = new("Close claim", false, CloseGuard),
        [(ClaimStatus.Declined, ClaimStatus.Closed)] = new("Close claim", false, _ => None),
        [(ClaimStatus.Closed, ClaimStatus.InReview)] = new("Reopen claim", true, _ => None),
    };

    public static IReadOnlyList<AvailableTransition> GetAvailableTransitions(TransitionContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        return Transitions
            .Where(t => t.Key.From == context.Status)
            .Select(t =>
            {
                var error = Check(context, t.Value);
                return new AvailableTransition(t.Key.To, t.Value.Label, t.Value.RequiresReason, error is null, error?.Message);
            })
            .ToList();
    }

    public static (TransitionOutcome? Outcome, DomainError? Error) Evaluate(TransitionContext context, ClaimStatus to, string? reason)
    {
        ArgumentNullException.ThrowIfNull(context);

        if (!Transitions.TryGetValue((context.Status, to), out var definition))
        {
            return (null, new DomainError("claim.transition.not_allowed", $"A claim cannot move from {context.Status} to {to}."));
        }

        if (Check(context, definition) is { } guardError)
        {
            return (null, guardError);
        }

        if (definition.RequiresReason && string.IsNullOrWhiteSpace(reason))
        {
            return (null, new DomainError("claim.transition.reason_required", $"A reason is required to move a claim to {to}."));
        }

        return (new TransitionOutcome(to, PendingWithAfter(to)), null);
    }

    private static DomainError? Check(TransitionContext context, Definition definition) =>
        context.PendingWith == PendingWith.Supervisor
            ? new DomainError("claim.pending_supervisor", "The claim is pending supervisor approval of a reserve change.")
            : definition.Guard(context);

    private static DomainError? ApproveGuard(TransitionContext c)
    {
        if (c.HasPendingReserve)
            return new DomainError("claim.approve.pending_reserve", "A reserve change is awaiting approval.");
        if (c.ApprovedReserveTotal <= 0)
            return new DomainError("claim.approve.no_reserve", "An approved reserve is required before approving the claim.");
        return null;
    }

    private static DomainError? CloseGuard(TransitionContext c) =>
        c.OutstandingTotal != 0
            ? new DomainError("claim.close.outstanding", $"Outstanding liability must be zero to close (currently {c.OutstandingTotal:0.00}).")
            : null;

    /// <summary>Who must act next after entering a status (also where a claim goes back to after a supervisor decision).</summary>
    public static PendingWith PendingWithAfter(ClaimStatus to) =>
        to == ClaimStatus.AwaitingInfo ? PendingWith.Claimant : PendingWith.Adjuster;
}
