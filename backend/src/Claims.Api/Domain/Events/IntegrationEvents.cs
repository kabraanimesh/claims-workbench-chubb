using Claims.Models.Enums;

namespace Claims.Api.Domain.Events;

// Outbox event contracts (ADR 0006). Serialized as JSON into outbox_messages.payload; Type = record name.

public sealed record MessageQueued(Guid MessageId, Guid ClaimId);

public sealed record MessageFailed(Guid MessageId, Guid ClaimId, Guid? CreatedById, string? LastError);

public sealed record ReserveChangeRequested(Guid ReserveTransactionId, Guid ClaimId, Guid RequestedById, ReserveCategory Category, decimal ResultingAmount);

public sealed record ReserveDecided(Guid ReserveTransactionId, Guid ClaimId, Guid AdjusterId, bool Approved, string? Note);

public sealed record ClaimStatusChanged(Guid ClaimId, ClaimStatus From, ClaimStatus To);

public sealed record DocumentUploaded(Guid DocumentId, Guid ClaimId);
