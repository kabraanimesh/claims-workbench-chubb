namespace Claims.Models.Entities;

/// <summary>
/// Append-only audit record (ADR 0007). The table is created by raw SQL (partitioned, UPDATE/DELETE blocked by
/// trigger) and excluded from EF migrations. Before/After hold JSON snapshots of changed fields.
/// </summary>
public class AuditLogEntry
{
    public long Id { get; set; }
    public DateTimeOffset OccurredAt { get; set; }
    public Guid? ActorId { get; set; }
    public string? ActorRole { get; set; }
    public required string Action { get; set; }
    public required string EntityType { get; set; }
    public required string EntityId { get; set; }
    public Guid? ClaimId { get; set; }
    public string? CorrelationId { get; set; }
    public string? Reason { get; set; }
    public string? Before { get; set; }
    public string? After { get; set; }
    /// <summary>Per-claim hash chain (tamper evidence) — populated once chaining is enabled.</summary>
    public string? PrevHash { get; set; }
    public string? Hash { get; set; }
}
