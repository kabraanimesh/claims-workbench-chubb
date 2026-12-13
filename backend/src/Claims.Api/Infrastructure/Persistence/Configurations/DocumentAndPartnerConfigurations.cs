using Claims.Models.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Claims.Api.Infrastructure.Persistence.Configurations;

internal sealed class DocumentConfiguration : IEntityTypeConfiguration<Document>
{
    public void Configure(EntityTypeBuilder<Document> b)
    {
        b.ToTable("documents");
        b.HasKey(d => d.Id);
        b.Property(d => d.FileName).HasMaxLength(255);
        b.Property(d => d.ContentType).HasMaxLength(100);
        b.Property(d => d.StorageKey).HasMaxLength(500);
        b.Property(d => d.Sha256).HasMaxLength(64).IsFixedLength();
        b.Property(d => d.IdempotencyKey).HasMaxLength(100);
        b.HasIndex(d => d.IdempotencyKey).IsUnique().HasFilter("\"idempotency_key\" IS NOT NULL");
        b.HasIndex(d => new { d.ClaimId, d.UploadedAt });
        b.HasOne<User>().WithMany().HasForeignKey(d => d.UploadedById).OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class RepairAssignmentConfiguration : IEntityTypeConfiguration<RepairAssignment>
{
    public void Configure(EntityTypeBuilder<RepairAssignment> b)
    {
        b.ToTable("repair_assignments");
        b.HasKey(a => a.Id);
        b.Property(a => a.Currency).HasMaxLength(3).IsFixedLength();
        b.HasOne(a => a.Repairer).WithMany().HasForeignKey(a => a.RepairerId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<User>().WithMany().HasForeignKey(a => a.AssignedById).OnDelete(DeleteBehavior.Restrict);
        b.HasIndex(a => a.ClaimId);
    }
}

internal sealed class MessageConfiguration : IEntityTypeConfiguration<Message>
{
    public void Configure(EntityTypeBuilder<Message> b)
    {
        b.ToTable("messages");
        b.HasKey(m => m.Id);
        b.Property(m => m.Subject).HasMaxLength(300);
        b.Property(m => m.Body).HasMaxLength(10000);
        b.Property(m => m.LastError).HasMaxLength(2000);
        b.Property(m => m.IdempotencyKey).HasMaxLength(100);
        b.HasIndex(m => m.IdempotencyKey).IsUnique().HasFilter("\"idempotency_key\" IS NOT NULL");
        b.HasIndex(m => new { m.ClaimId, m.CreatedAt });
        b.HasOne(m => m.Assignment).WithMany().HasForeignKey(m => m.AssignmentId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<User>().WithMany().HasForeignKey(m => m.CreatedById).OnDelete(DeleteBehavior.Restrict);
        b.HasMany(m => m.DeliveryAttempts).WithOne().HasForeignKey(a => a.MessageId).OnDelete(DeleteBehavior.Cascade);
    }
}

internal sealed class MessageDeliveryAttemptConfiguration : IEntityTypeConfiguration<MessageDeliveryAttempt>
{
    public void Configure(EntityTypeBuilder<MessageDeliveryAttempt> b)
    {
        b.ToTable("message_delivery_attempts");
        b.HasKey(a => a.Id);
        b.Property(a => a.Error).HasMaxLength(2000);
        b.Property(a => a.ProviderMessageId).HasMaxLength(200);
        b.HasIndex(a => new { a.MessageId, a.AttemptNo }).IsUnique();
    }
}
