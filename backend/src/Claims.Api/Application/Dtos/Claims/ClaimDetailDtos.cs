using Claims.Api.Application.Dtos.Common;
using Claims.Api.Domain.Rules;
using Claims.Models.Enums;

namespace Claims.Api.Application.Dtos.Claims;

public sealed record ClaimDetailDto(
    Guid Id,
    string ClaimNumber,
    string SourceSystem,
    string ExternalReference,
    string MarketCode,
    LineOfBusiness LineOfBusiness,
    string Currency,
    ClaimStatus Status,
    PendingWith PendingWith,
    ClaimPriority Priority,
    DateTimeOffset ReportedAt,
    DateTimeOffset SlaDueAt,
    SlaState? SlaState,
    DateTimeOffset? ClosedAt,
    DateTimeOffset UpdatedAt,
    // Optimistic-concurrency version; also returned as the ETag header.
    int Version,
    // True when the caller is the assigned adjuster and may change the claim.
    bool CanEdit,
    UserSummaryDto AssignedAdjuster,
    PolicySummaryDto Policy,
    PolicyholderDto Policyholder,
    LossEventDto? LossEvent,
    IReadOnlyList<InsuredItemDto> InsuredItems,
    IReadOnlyList<PartyDto> Parties,
    FinancialSummaryDto Financials,
    IReadOnlyList<AllowedTransitionDto> AllowedTransitions,
    RepairAssignmentSummaryDto? CurrentRepair);

public sealed record PolicySummaryDto(
    Guid Id,
    string PolicyNumber,
    PolicyStatus Status,
    DateOnly EffectiveFrom,
    DateOnly EffectiveTo,
    MoneyDto SumInsured,
    MoneyDto Excess,
    IReadOnlyList<CoverageDto> Coverages);

public sealed record CoverageDto(string Name, MoneyDto Limit, MoneyDto Excess);

public sealed record PolicyholderDto(Guid Id, PolicyholderKind Kind, string FullName, string? Email, string? Phone, AddressDto Address);

public sealed record LossEventDto(DateTimeOffset OccurredAt, LossCause Cause, string Description, AddressDto Location, string? PoliceReportRef);

public sealed record InsuredItemDto(Guid Id, InsuredItemType ItemType, string Description, VehicleDto? Vehicle, PropertyDto? Property);

public sealed record VehicleDto(string? Vin, string? RegistrationPlate, string? Make, string? Model, int? Year, int? Mileage);

public sealed record PropertyDto(AddressDto? Address, string? ConstructionType, int? YearBuilt, int? Bedrooms);

public sealed record PartyDto(Guid Id, PartyRole Role, string Name, string? Email, string? Phone);

public sealed record FinancialSummaryDto(
    MoneyDto ApprovedReserve,
    MoneyDto PendingReserve,
    MoneyDto Paid,
    MoneyDto Outstanding,
    bool HasPendingReserve,
    IReadOnlyList<CategoryFinancialsDto> Categories,
    IReadOnlyList<PendingReserveChangeDto> PendingChanges);

/// <summary>A reserve change above the adjuster's authority, waiting for the supervisor.</summary>
public sealed record PendingReserveChangeDto(
    Guid Id, ReserveCategory Category, MoneyDto Change, MoneyDto RequestedAmount, string Reason, Guid RequestedById, DateTimeOffset RequestedAt);

public sealed record CategoryFinancialsDto(ReserveCategory Category, MoneyDto ApprovedReserve, MoneyDto PendingReserve, MoneyDto Paid, MoneyDto Outstanding);

/// <summary>A lifecycle move from the current status. Blocked moves are included so the UI can explain why.</summary>
public sealed record AllowedTransitionDto(ClaimStatus To, string Label, bool RequiresReason, bool IsAllowed, string? BlockedReason);

public sealed record RepairAssignmentSummaryDto(Guid Id, Guid RepairerId, string RepairerName, AssignmentStatus Status, MoneyDto? Estimate, DateTimeOffset AssignedAt);

public sealed record TransitionRequestDto(ClaimStatus ToStatus, string? Reason);

public sealed record AddNoteRequestDto(string Body);

public sealed record NoteDto(Guid Id, Guid ClaimId, string Body, UserSummaryDto CreatedBy, DateTimeOffset CreatedAt);
