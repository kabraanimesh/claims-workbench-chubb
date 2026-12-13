namespace Claims.Models.Entities;

/// <summary>
/// Transactional outbox row (ADR 0006): written in the same transaction as the business change,
/// claimed by the worker with FOR UPDATE SKIP LOCKED and a lease.
/// </summary>
public class OutboxMessage
{
    public Guid Id { get; set; } = Guid.CreateVersion7();
    public required string Type { get; set; }
    /// <summary>JSON payload.</summary>
    public required string Payload { get; set; }
    public DateTimeOffset OccurredAt { get; set; }
    public DateTimeOffset AvailableAt { get; set; }
    public DateTimeOffset? ProcessedAt { get; set; }
    public int Attempts { get; set; }
    public string? LastError { get; set; }
    public string? LockedBy { get; set; }
    public DateTimeOffset? LockedUntil { get; set; }
    public string? CorrelationId { get; set; }
}
