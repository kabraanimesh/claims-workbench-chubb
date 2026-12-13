using Claims.Models.Common;
using Claims.Models.Enums;

namespace Claims.Models.Entities;

/// <summary>In-app notification for the notification bar (phase 10).</summary>
public class Notification : IEntity
{
    public Guid Id { get; set; } = Guid.CreateVersion7();
    public Guid UserId { get; set; }
    public NotificationType Type { get; set; }
    public required string Title { get; set; }
    public required string Body { get; set; }
    public Guid? ClaimId { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset? ReadAt { get; set; }
}
