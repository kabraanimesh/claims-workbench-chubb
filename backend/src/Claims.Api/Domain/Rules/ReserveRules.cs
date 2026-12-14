using Claims.Models.Enums;

namespace Claims.Api.Domain.Rules;

/// <summary>Which reserve categories a claim can carry, and when its reserves may still change.</summary>
public static class ReserveRules
{
    private static readonly ReserveCategory[] Motor =
        [ReserveCategory.OwnDamage, ReserveCategory.ThirdPartyProperty, ReserveCategory.ThirdPartyInjury, ReserveCategory.Expenses];

    private static readonly ReserveCategory[] Property =
        [ReserveCategory.PropertyDamage, ReserveCategory.ThirdPartyProperty, ReserveCategory.ThirdPartyInjury, ReserveCategory.Expenses];

    public static IReadOnlyList<ReserveCategory> CategoriesFor(LineOfBusiness lineOfBusiness) =>
        lineOfBusiness == LineOfBusiness.Motor ? Motor : Property;

    /// <summary>Why reserves can no longer change, or null while they can.</summary>
    public static DomainError? CheckCanChange(ClaimStatus status) => status switch
    {
        ClaimStatus.Closed => new DomainError("reserve.claim_closed", "Reserves cannot change on a closed claim."),
        ClaimStatus.Declined => new DomainError("reserve.claim_declined", "Reserves cannot change on a declined claim."),
        _ => null,
    };
}
