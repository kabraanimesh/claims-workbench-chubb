using Claims.Api.Application.Dtos.Common;
using Claims.Models.Enums;

namespace Claims.Api.Application.Dtos.Partners;

public sealed record RepairerDto(Guid Id, string Name, RepairerSpecialism Specialism, string MarketCode, string Email, string? Phone, decimal Rating);

/// <param name="Specialism">Motor or Property also include repairers that do both.</param>
public sealed record RepairerQueryDto(RepairerSpecialism? Specialism, string? Market);

public sealed record AssignRepairerRequestDto(Guid RepairerId);

public sealed record RepairAssignmentDto(Guid Id, RepairerDto Repairer, AssignmentStatus Status, MoneyDto? Estimate, UserSummaryDto AssignedBy, DateTimeOffset AssignedAt);

public sealed record SendMessageRequestDto(string Subject, string Body);

public sealed record DeliveryAttemptDto(int AttemptNo, DateTimeOffset AttemptedAt, DeliveryOutcome Outcome, string? Error, string? ProviderMessageId);

/// <param name="CreatedBy">Null for replies from the repairer.</param>
/// <param name="Recipient">The repairer it went to or came from.</param>
public sealed record MessageDto(
    Guid Id,
    Guid ClaimId,
    MessageDirection Direction,
    string Subject,
    string Body,
    MessageStatus Status,
    int AttemptCount,
    int MaxAttempts,
    string? LastError,
    UserSummaryDto? CreatedBy,
    string? Recipient,
    DateTimeOffset CreatedAt,
    DateTimeOffset? DeliveredAt,
    bool CanRetry,
    IReadOnlyList<DeliveryAttemptDto> Attempts);

public sealed record SentMessageDto(MessageDto Message, bool Replayed);
