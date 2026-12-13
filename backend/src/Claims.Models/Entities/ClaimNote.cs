using Claims.Models.Common;

namespace Claims.Models.Entities;

public class ClaimNote : IEntity, IAudited
{
    public Guid Id { get; set; } = Guid.CreateVersion7();
    public Guid ClaimId { get; set; }
    public required string Body { get; set; }
    public Guid CreatedById { get; set; }
    public User? CreatedBy { get; set; }
    public DateTimeOffset CreatedAt { get; set; }

    Guid? IAudited.AuditClaimId => ClaimId;
}
