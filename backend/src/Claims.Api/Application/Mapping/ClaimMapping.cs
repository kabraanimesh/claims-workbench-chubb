using Claims.Api.Application.Dtos.Claims;
using Claims.Api.Application.Dtos.Common;
using Claims.Api.Application.Interfaces;
using Claims.Api.Domain.Rules;
using Claims.Models.Entities;
using Claims.Models.Enums;
using static Claims.Api.Application.Mapping.CommonMapping;

namespace Claims.Api.Application.Mapping;

internal static class ClaimMapping
{
    public const string NotAssignedReason = "Only the assigned adjuster can change this claim.";

    /// <summary>SLA applies until the claim is closed.</summary>
    public static SlaState? SlaStateFor(ClaimStatus status, DateTimeOffset dueAt, DateTimeOffset now) =>
        status == ClaimStatus.Closed ? null : SlaPolicy.StateAt(dueAt, now);

    public static TransitionContext ToTransitionContext(Claim claim, ClaimFinancials financials) =>
        new(claim.Status, claim.PendingWith, financials.ApprovedReserveTotal, financials.HasPendingReserve, financials.OutstandingTotal);

    public static CaseloadPageDto ToPage(CaseloadResult result, CaseloadCriteria criteria) => new(
        result.Rows.Select(r => ToListItem(r, criteria.Now)).ToList(),
        criteria.Page,
        criteria.PageSize,
        result.TotalCount,
        new CaseloadCountsDto(result.Counts.MyActions, result.Counts.WaitingOnOthers, result.Counts.All));

    private static ClaimListItemDto ToListItem(CaseloadRow r, DateTimeOffset now) => new(
        r.Id, r.ClaimNumber, r.PolicyholderName, r.PolicyNumber, r.LineOfBusiness, r.LossCause, r.InsuredItem,
        r.Status, r.PendingWith, r.Priority, r.ReportedAt, r.SlaDueAt, SlaStateFor(r.Status, r.SlaDueAt, now),
        Money(r.Outstanding, r.Currency), r.HasPendingReserve, r.AssignedAdjusterName, r.UpdatedAt);

    public static ClaimDetailDto ToDetail(Claim claim, bool canEdit, DateTimeOffset now)
    {
        var policy = claim.Policy ?? throw new InvalidOperationException("Claim loaded without its policy.");
        var holder = policy.Policyholder ?? throw new InvalidOperationException("Policy loaded without its policyholder.");
        var adjuster = claim.AssignedAdjuster ?? throw new InvalidOperationException("Claim loaded without its adjuster.");
        var financials = FinancialCalculator.Calculate(claim.ReserveTransactions, claim.Payments);
        var currency = claim.Currency;

        var transitions = ClaimStateMachine.GetAvailableTransitions(ToTransitionContext(claim, financials))
            .Select(t => canEdit
                ? new AllowedTransitionDto(t.To, t.Label, t.RequiresReason, t.IsAllowed, t.BlockedReason)
                : new AllowedTransitionDto(t.To, t.Label, t.RequiresReason, false, NotAssignedReason))
            .ToList();

        var repair = claim.RepairAssignments
            .Where(a => a.Status != AssignmentStatus.Cancelled)
            .OrderByDescending(a => a.AssignedAt)
            .Select(a => new RepairAssignmentSummaryDto(
                a.Id, a.RepairerId, a.Repairer?.Name ?? "Unknown repairer", a.Status,
                a.EstimateAmount is { } estimate ? Money(estimate, a.Currency) : null, a.AssignedAt))
            .FirstOrDefault();

        return new ClaimDetailDto(
            claim.Id, claim.ClaimNumber, claim.SourceSystem, claim.ExternalReference, claim.MarketCode,
            claim.LineOfBusiness, currency, claim.Status, claim.PendingWith, claim.Priority,
            claim.ReportedAt, claim.SlaDueAt, SlaStateFor(claim.Status, claim.SlaDueAt, now), claim.ClosedAt, claim.UpdatedAt,
            claim.Version, canEdit,
            new UserSummaryDto(adjuster.Id, adjuster.DisplayName),
            new PolicySummaryDto(
                policy.Id, policy.PolicyNumber, policy.Status, policy.EffectiveFrom, policy.EffectiveTo,
                Money(policy.SumInsured, policy.Currency), Money(policy.Excess, policy.Currency),
                policy.Coverages.Select(c => new CoverageDto(c.Name, Money(c.Limit, policy.Currency), Money(c.Excess, policy.Currency))).ToList()),
            new PolicyholderDto(holder.Id, holder.Kind, holder.FullName, holder.Email, holder.Phone, holder.Address.ToDto()),
            claim.LossEvent is { } loss
                ? new LossEventDto(loss.OccurredAt, loss.Cause, loss.Description, loss.Location.ToDto(), loss.PoliceReportRef)
                : null,
            claim.InsuredItems.OrderBy(i => i.Id).Select(ToDto).ToList(),
            claim.Parties.OrderBy(p => p.Role).ThenBy(p => p.Name, StringComparer.Ordinal)
                .Select(p => new PartyDto(p.Id, p.Role, p.Name, p.Contact.Email, p.Contact.Phone)).ToList(),
            ToDto(financials, currency, claim.ReserveTransactions),
            transitions,
            repair);
    }

    private static InsuredItemDto ToDto(InsuredItem item) => new(
        item.Id,
        item.ItemType,
        item.Description,
        item.Vehicle is { } v ? new VehicleDto(v.Vin, v.RegistrationPlate, v.Make, v.Model, v.Year, v.Mileage) : null,
        item.Property is { } p ? new PropertyDto(p.Address?.ToDto(), p.ConstructionType, p.YearBuilt, p.Bedrooms) : null);

    public static FinancialSummaryDto ToDto(ClaimFinancials f, string currency, IEnumerable<ReserveTransaction> ledger) => new(
        Money(f.ApprovedReserveTotal, currency),
        Money(f.Categories.Sum(c => c.PendingReserve), currency),
        Money(f.PaidTotal, currency),
        Money(f.OutstandingTotal, currency),
        f.HasPendingReserve,
        f.Categories.Select(c => new CategoryFinancialsDto(
            c.Category, Money(c.ApprovedReserve, currency), Money(c.PendingReserve, currency),
            Money(c.Paid, currency), Money(c.Outstanding, currency))).ToList(),
        ledger.Where(r => r.Status == ReserveStatus.PendingApproval)
            .OrderBy(r => r.RequestedAt)
            .Select(r => new PendingReserveChangeDto(r.Id, r.Category, Money(r.AmountDelta, currency), Money(r.ResultingAmount, currency),
                r.Reason, r.RequestedById, r.RequestedAt))
            .ToList());

    public static NoteDto ToDto(ClaimNote note, string authorName) =>
        new(note.Id, note.ClaimId, note.Body, new UserSummaryDto(note.CreatedById, authorName), note.CreatedAt);

    public static NoteDto ToDto(NoteRow row) =>
        new(row.Id, row.ClaimId, row.Body, new UserSummaryDto(row.CreatedById, row.CreatedByName), row.CreatedAt);

    public static UserSummaryDto ToSummary(User user) => new(user.Id, user.DisplayName);
}
