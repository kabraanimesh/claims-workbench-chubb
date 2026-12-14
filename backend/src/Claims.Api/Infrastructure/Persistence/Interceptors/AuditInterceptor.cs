using System.Text.Json;
using System.Text.Json.Serialization;
using Claims.Api.Application.Interfaces;
using Claims.Models.Common;
using Claims.Models.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace Claims.Api.Infrastructure.Persistence.Interceptors;

/// <summary>
/// Runs inside every SaveChanges, so its writes share the business change's transaction (ADR 0007):
/// maintains timestamps, bumps the concurrency version, and appends audit rows for <see cref="IAudited"/> entities.
/// </summary>
public sealed class AuditInterceptor(IRequestContext requestContext, IClock clock) : SaveChangesInterceptor
{
    // Fields that change on every write and carry no business meaning, or must never be copied into the log.
    private static readonly HashSet<string> IgnoredFields =
        [nameof(IHasTimestamps.UpdatedAt), nameof(IHasTimestamps.CreatedAt), nameof(IVersioned.Version), nameof(User.PasswordHash)];

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        Converters = { new JsonStringEnumConverter() },
    };

    public override ValueTask<InterceptionResult<int>> SavingChangesAsync(
        DbContextEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default)
    {
        if (eventData.Context is ClaimsDbContext context)
        {
            Apply(context);
        }
        return base.SavingChangesAsync(eventData, result, cancellationToken);
    }

    public override InterceptionResult<int> SavingChanges(DbContextEventData eventData, InterceptionResult<int> result)
    {
        if (eventData.Context is ClaimsDbContext context)
        {
            Apply(context);
        }
        return base.SavingChanges(eventData, result);
    }

    private void Apply(ClaimsDbContext context)
    {
        context.ChangeTracker.DetectChanges();
        var now = clock.UtcNow;
        var entries = context.ChangeTracker.Entries().ToList();

        foreach (var entry in entries)
        {
            StampTimestamps(entry, now);
            BumpVersion(entry);
        }

        if (context.AuditSuppressed) return;

        foreach (var entry in entries.Where(e => e.Entity is IAudited))
        {
            if (BuildAuditEntry(entry, context.PendingAudit, now) is { } audit)
            {
                context.AuditLog.Add(audit);
            }
        }
    }

    private static void StampTimestamps(EntityEntry entry, DateTimeOffset now)
    {
        if (entry.Entity is not IHasTimestamps stamped) return;
        if (entry.State == EntityState.Added)
        {
            // Respect explicit values (imported/seeded history); otherwise stamp now.
            if (stamped.CreatedAt == default) stamped.CreatedAt = now;
            if (stamped.UpdatedAt == default) stamped.UpdatedAt = stamped.CreatedAt;
        }
        else if (entry.State == EntityState.Modified)
        {
            stamped.UpdatedAt = now;
        }
    }

    private static void BumpVersion(EntityEntry entry)
    {
        if (entry.Entity is not IVersioned || entry.State != EntityState.Modified) return;
        var version = entry.Property(nameof(IVersioned.Version));
        // OriginalValue is what the WHERE clause checks (set from If-Match by the repository); write original + 1.
        version.CurrentValue = (int)version.OriginalValue! + 1;
    }

    private AuditLogEntry? BuildAuditEntry(EntityEntry entry, AuditInfo? audit, DateTimeOffset now)
    {
        Dictionary<string, object?>? before = null;
        Dictionary<string, object?>? after = null;
        var properties = entry.Properties.Where(p => !IgnoredFields.Contains(p.Metadata.Name)).ToList();

        switch (entry.State)
        {
            case EntityState.Added:
                after = properties.ToDictionary(p => p.Metadata.Name, p => p.CurrentValue);
                foreach (var (name, value) in audit?.Details ?? new Dictionary<string, object?>()) after[name] = value;
                break;
            case EntityState.Modified:
                var changed = properties.Where(p => p.IsModified && !Equals(p.OriginalValue, p.CurrentValue)).ToList();
                if (changed.Count == 0) return null; // e.g. a claim "touched" only to bump its version
                before = changed.ToDictionary(p => p.Metadata.Name, p => p.OriginalValue);
                after = changed.ToDictionary(p => p.Metadata.Name, p => p.CurrentValue);
                break;
            case EntityState.Deleted:
                before = properties.ToDictionary(p => p.Metadata.Name, p => p.OriginalValue);
                break;
            default:
                return null;
        }

        var entityName = entry.Metadata.ClrType.Name;
        var key = string.Join(",", entry.Metadata.FindPrimaryKey()!.Properties.Select(p => entry.Property(p.Name).CurrentValue));
        var verb = entry.State switch
        {
            EntityState.Added => "Created",
            EntityState.Deleted => "Deleted",
            _ => "Updated",
        };

        return new AuditLogEntry
        {
            OccurredAt = now,
            ActorId = requestContext.UserId,
            ActorRole = requestContext.IsSystem ? "System" : requestContext.Role?.ToString(),
            Action = audit?.Action ?? $"{entityName}{verb}",
            EntityType = entityName,
            EntityId = key,
            ClaimId = ((IAudited)entry.Entity).AuditClaimId,
            CorrelationId = requestContext.CorrelationId,
            Reason = audit?.Reason,
            Before = before is null ? null : JsonSerializer.Serialize(before, JsonOptions),
            After = after is null ? null : JsonSerializer.Serialize(after, JsonOptions),
        };
    }
}
