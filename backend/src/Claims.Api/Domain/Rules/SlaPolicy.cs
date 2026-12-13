using Claims.Models.Enums;

namespace Claims.Api.Domain.Rules;

public enum SlaState { OnTrack, DueSoon, Breached }

/// <summary>
/// Service-level targets by priority. The SLA means "next action due": the clock starts when the claim is reported
/// and restarts at every status change, so a claim breaches when it sits in one stage too long.
/// "Due soon" = within 48 hours.
/// </summary>
public static class SlaPolicy
{
    public static readonly TimeSpan DueSoonWindow = TimeSpan.FromHours(48);

    public static TimeSpan TargetFor(ClaimPriority priority) => priority switch
    {
        ClaimPriority.Urgent => TimeSpan.FromDays(2),
        ClaimPriority.High => TimeSpan.FromDays(5),
        ClaimPriority.Normal => TimeSpan.FromDays(10),
        _ => TimeSpan.FromDays(20),
    };

    public static DateTimeOffset DueAt(ClaimPriority priority, DateTimeOffset reportedAt) => reportedAt + TargetFor(priority);

    public static SlaState StateAt(DateTimeOffset dueAt, DateTimeOffset now) =>
        now > dueAt ? SlaState.Breached : dueAt - now <= DueSoonWindow ? SlaState.DueSoon : SlaState.OnTrack;
}
