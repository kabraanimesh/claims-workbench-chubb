using Claims.Models.Enums;

namespace Claims.Api.Domain.Rules;

/// <summary>Who can repair what, and when a claim may still involve a repairer.</summary>
public static class RepairerRules
{
    public static RepairerSpecialism SpecialismFor(LineOfBusiness lob) =>
        lob == LineOfBusiness.Motor ? RepairerSpecialism.Motor : RepairerSpecialism.Property;

    /// <summary>A repairer with specialism <c>Both</c> serves either line of business.</summary>
    public static bool Serves(RepairerSpecialism repairer, RepairerSpecialism wanted) =>
        repairer == wanted || repairer == RepairerSpecialism.Both;

    /// <summary>Closed and declined claims have no repair work left.</summary>
    public static DomainError? CheckClaimOpen(ClaimStatus status) => status is ClaimStatus.Closed or ClaimStatus.Declined
        ? new DomainError("repairer.claim_closed", $"This claim is {status.ToString().ToLowerInvariant()}, so repairers can't be assigned or messaged.")
        : null;
}

/// <summary>
/// Retry schedule for outbound messages (ADR 0006): exponential steps with ±20% jitter so a provider outage doesn't
/// make every message retry in the same second. Five attempts, then the message is Failed.
/// </summary>
public static class DeliveryPolicy
{
    public const int MaxAttempts = 5;

    /// <summary>Multiples of the base delay after attempt 1, 2, 3, 4: with 10 s that is 10 s, 30 s, 2 min, 10 min.</summary>
    private static readonly int[] Steps = [1, 3, 12, 60];

    public const double Jitter = 0.2;

    /// <param name="failedAttempt">The attempt that just failed, from 1.</param>
    /// <param name="random">A value in [0, 1); 0.5 means no jitter.</param>
    public static TimeSpan DelayAfter(int failedAttempt, TimeSpan baseDelay, double random)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(failedAttempt, 1);
        var step = Steps[Math.Min(failedAttempt, Steps.Length) - 1];
        var factor = 1 + Jitter * (2 * Math.Clamp(random, 0, 1) - 1);
        return TimeSpan.FromTicks((long)(baseDelay.Ticks * step * factor));
    }

    public static bool CanRetry(int attemptsMade) => attemptsMade < MaxAttempts;
}
