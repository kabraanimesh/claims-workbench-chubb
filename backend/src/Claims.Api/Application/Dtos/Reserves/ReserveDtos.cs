using Claims.Models.Enums;

namespace Claims.Api.Application.Dtos.Reserves;

/// <summary>Supervisor decision on a pending reserve change. A note is required to reject.</summary>
public sealed record ReserveDecisionRequestDto(string? Note);

public sealed record ReserveDecisionDto(Guid Id, Guid ClaimId, ReserveStatus Status, DateTimeOffset DecidedAt, string? Note, PendingWith ClaimPendingWith);
