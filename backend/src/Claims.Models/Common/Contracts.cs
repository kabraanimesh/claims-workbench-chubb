namespace Claims.Models.Common;

/// <summary>Entity with a UUIDv7 primary key.</summary>
public interface IEntity
{
    Guid Id { get; }
}

/// <summary>Optimistic concurrency token, exposed to clients as the ETag (ADR 0010).</summary>
public interface IVersioned
{
    int Version { get; set; }
}

/// <summary>Creation/update timestamps maintained by the persistence layer.</summary>
public interface IHasTimestamps
{
    DateTimeOffset CreatedAt { get; set; }
    DateTimeOffset UpdatedAt { get; set; }
}

/// <summary>
/// Marks entities whose changes are written to the append-only audit log (ADR 0007).
/// <see cref="AuditClaimId"/> links the audit row to a claim so the claim timeline can be built from it.
/// </summary>
public interface IAudited
{
    Guid? AuditClaimId { get; }
}
