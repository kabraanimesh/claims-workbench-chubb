using Claims.Api.Application.Interfaces;
using Claims.Models.Enums;

namespace Claims.Api.Application.Security;

/// <summary>
/// Row-level access. Adjusters read claims in their own market and change only claims assigned to them;
/// supervisors read their team's claims and decide reserve approvals. Callers that may not read a claim get
/// 404, so other markets' claim ids are not confirmed to exist.
/// </summary>
internal static class ClaimAccess
{
    public static bool CanRead(IRequestContext user, string marketCode, Guid? adjusterSupervisorId) => user.Role switch
    {
        UserRole.Adjuster => string.Equals(user.MarketCode, marketCode, StringComparison.Ordinal),
        UserRole.Supervisor => user.UserId is { } id && adjusterSupervisorId == id,
        _ => false,
    };

    public static bool CanRead(IRequestContext user, ClaimAccessInfo claim) =>
        CanRead(user, claim.MarketCode, claim.SupervisorId);

    public static bool CanWork(IRequestContext user, Guid assignedAdjusterId) =>
        user.Role == UserRole.Adjuster && user.UserId == assignedAdjusterId;
}
