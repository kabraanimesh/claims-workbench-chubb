using Claims.Models.Common;
using Claims.Models.Enums;

namespace Claims.Models.Entities;

/// <summary>Document metadata. The binary lives in object storage under <see cref="StorageKey"/> (ADR 0008).</summary>
public class Document : IEntity, IAudited
{
    public Guid Id { get; set; } = Guid.CreateVersion7();
    public Guid ClaimId { get; set; }
    public DocumentCategory Category { get; set; }
    public required string FileName { get; set; }
    public required string ContentType { get; set; }
    public long SizeBytes { get; set; }
    public required string StorageKey { get; set; }
    public required string Sha256 { get; set; }
    public DocumentStatus Status { get; set; } = DocumentStatus.Available;
    public Guid UploadedById { get; set; }
    public DateTimeOffset UploadedAt { get; set; }
    public string? IdempotencyKey { get; set; }

    Guid? IAudited.AuditClaimId => ClaimId;
}
