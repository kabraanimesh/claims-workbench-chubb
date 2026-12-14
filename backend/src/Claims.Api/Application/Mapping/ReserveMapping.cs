using Claims.Api.Application.Dtos.Common;
using Claims.Api.Application.Dtos.Reserves;
using Claims.Api.Application.Interfaces;
using static Claims.Api.Application.Mapping.CommonMapping;

namespace Claims.Api.Application.Mapping;

internal static class ReserveMapping
{
    public static ReserveEntryDto ToDto(ReserveLedgerRow r) => new(
        r.Id,
        r.Category,
        Money(r.AmountDelta, r.Currency),
        Money(r.ResultingAmount, r.Currency),
        r.Status,
        r.Reason,
        new UserSummaryDto(r.RequestedById, r.RequestedByName),
        r.RequestedAt,
        r.DecidedById is { } deciderId ? new UserSummaryDto(deciderId, r.DecidedByName ?? "Unknown user") : null,
        r.DecidedAt,
        r.DecisionNote);
}
