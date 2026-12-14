using Claims.Api.Application.Dtos.Common;
using Claims.Api.Application.Dtos.Partners;
using Claims.Api.Application.Interfaces;
using Claims.Api.Domain.Rules;
using Claims.Models.Entities;
using Claims.Models.Enums;
using static Claims.Api.Application.Mapping.CommonMapping;

namespace Claims.Api.Application.Mapping;

internal static class PartnerMapping
{
    public static RepairerDto ToDto(Repairer r) => new(r.Id, r.Name, r.Specialism, r.MarketCode, r.Email, r.Phone, r.Rating);

    public static RepairAssignmentDto ToDto(RepairAssignment a, Repairer repairer, UserSummaryDto assignedBy) => new(
        a.Id, ToDto(repairer), a.Status, a.EstimateAmount is { } estimate ? Money(estimate, a.Currency) : null, assignedBy, a.AssignedAt);

    public static MessageDto ToDto(MessageRow row, bool callerCanWork) => ToDto(row.Message, row.CreatedByName, row.RecipientName, callerCanWork);

    public static MessageDto ToDto(Message m, string? createdByName, string? recipientName, bool callerCanWork) => new(
        m.Id,
        m.ClaimId,
        m.Direction,
        m.Subject,
        m.Body,
        m.Status,
        m.AttemptCount,
        DeliveryPolicy.MaxAttempts,
        m.LastError,
        m.CreatedById is { } by ? new UserSummaryDto(by, createdByName ?? "Unknown user") : null,
        recipientName,
        m.CreatedAt,
        m.DeliveredAt,
        callerCanWork && CanRetry(m),
        m.DeliveryAttempts.OrderBy(a => a.AttemptNo)
            .Select(a => new DeliveryAttemptDto(a.AttemptNo, a.AttemptedAt, a.Outcome, a.Error, a.ProviderMessageId))
            .ToList());

    public static bool CanRetry(Message m) => m.Direction == MessageDirection.Outbound && m.Status == MessageStatus.Failed;
}
