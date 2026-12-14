using Claims.Api.Application.Dtos.Claims;
using Claims.Api.Application.Dtos.Common;
using Claims.Models.Enums;

namespace Claims.Api.Application.Dtos.Reserves;

/// <summary>Supervisor decision on a pending reserve change. A note is required to reject.</summary>
public sealed record ReserveDecisionRequestDto(string? Note);

/// <summary>Set a category's reserve to a new total. The API records the difference in the ledger.</summary>
public sealed record ReserveChangeRequestDto(ReserveCategory Category, decimal NewAmount, string Reason);

/// <summary>
/// The outcome of a reserve change: <c>Approved</c> when within the adjuster's authority, otherwise
/// <c>PendingApproval</c> with the claim now pending with the supervisor. Carries the updated claim (and its ETag).
/// </summary>
public sealed record ReserveChangeResultDto(Guid Id, ReserveStatus Status, ClaimDetailDto Claim);

/// <summary>One row of the append-only reserve ledger.</summary>
public sealed record ReserveEntryDto(
    Guid Id,
    ReserveCategory Category,
    MoneyDto Change,
    MoneyDto ResultingAmount,
    ReserveStatus Status,
    string Reason,
    UserSummaryDto RequestedBy,
    DateTimeOffset RequestedAt,
    UserSummaryDto? DecidedBy,
    DateTimeOffset? DecidedAt,
    string? DecisionNote);

/// <param name="Categories">Categories this claim's line of business can carry.</param>
/// <param name="CanChange">Whether the caller may change reserves now; <paramref name="BlockedReason"/> says why not.</param>
/// <param name="AuthorityLimit">The caller's own limit on total incurred, when they work the claim.</param>
/// <param name="Entries">Newest first.</param>
public sealed record ReserveLedgerDto(
    IReadOnlyList<ReserveCategory> Categories,
    bool CanChange,
    string? BlockedReason,
    MoneyDto? AuthorityLimit,
    IReadOnlyList<ReserveEntryDto> Entries);

public sealed record ReserveDecisionDto(Guid Id, Guid ClaimId, ReserveStatus Status, DateTimeOffset DecidedAt, string? Note, PendingWith ClaimPendingWith);
