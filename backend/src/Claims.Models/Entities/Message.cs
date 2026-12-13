using Claims.Models.Common;
using Claims.Models.Enums;

namespace Claims.Models.Entities;

/// <summary>A message to/from a partner repairer. Delivered asynchronously via the outbox (ADR 0006).</summary>
public class Message : IEntity, IAudited
{
    public Guid Id { get; set; } = Guid.CreateVersion7();
    public Guid ClaimId { get; set; }
    public Guid? AssignmentId { get; set; }
    public RepairAssignment? Assignment { get; set; }
    public MessageDirection Direction { get; set; } = MessageDirection.Outbound;
    public MessageChannel Channel { get; set; } = MessageChannel.Email;
    public required string Subject { get; set; }
    public required string Body { get; set; }
    public MessageStatus Status { get; set; } = MessageStatus.Queued;
    public int AttemptCount { get; set; }
    public string? LastError { get; set; }
    public Guid? CreatedById { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset? DeliveredAt { get; set; }
    public string? IdempotencyKey { get; set; }
    public List<MessageDeliveryAttempt> DeliveryAttempts { get; set; } = [];

    Guid? IAudited.AuditClaimId => ClaimId;
}
