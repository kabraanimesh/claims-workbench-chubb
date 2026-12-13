using Claims.Models.Common;
using Claims.Models.Enums;

namespace Claims.Models.Entities;

public class MessageDeliveryAttempt : IEntity
{
    public Guid Id { get; set; } = Guid.CreateVersion7();
    public Guid MessageId { get; set; }
    public int AttemptNo { get; set; }
    public DateTimeOffset AttemptedAt { get; set; }
    public DeliveryOutcome Outcome { get; set; }
    public string? Error { get; set; }
    public string? ProviderMessageId { get; set; }
}
