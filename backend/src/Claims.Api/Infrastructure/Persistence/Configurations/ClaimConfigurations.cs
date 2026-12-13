using Claims.Models.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Claims.Api.Infrastructure.Persistence.Configurations;

internal sealed class ClaimConfiguration : IEntityTypeConfiguration<Claim>
{
    public void Configure(EntityTypeBuilder<Claim> b)
    {
        b.ToTable("claims");
        b.HasKey(c => c.Id);
        b.Property(c => c.ClaimNumber).HasMaxLength(40);
        b.HasIndex(c => c.ClaimNumber).IsUnique();
        b.HasIndex(c => c.ClaimNumber, "ix_claims_claim_number_trgm").HasMethod("gin").HasOperators("gin_trgm_ops");
        b.Property(c => c.SourceSystem).HasMaxLength(50);
        b.Property(c => c.ExternalReference).HasMaxLength(100);
        b.HasIndex(c => new { c.SourceSystem, c.ExternalReference }).IsUnique();
        b.Property(c => c.MarketCode).HasMaxLength(8);
        b.Property(c => c.Currency).HasMaxLength(3).IsFixedLength();

        // Optimistic concurrency token, surfaced as the ETag (ADR 0010). Incremented by the audit interceptor.
        b.Property(c => c.Version).IsConcurrencyToken();

        b.HasOne(c => c.Policy).WithMany().HasForeignKey(c => c.PolicyId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<Market>().WithMany().HasForeignKey(c => c.MarketCode).OnDelete(DeleteBehavior.Restrict);
        b.HasOne(c => c.AssignedAdjuster).WithMany().HasForeignKey(c => c.AssignedAdjusterId).OnDelete(DeleteBehavior.Restrict);

        b.HasOne(c => c.LossEvent).WithOne().HasForeignKey<LossEvent>(l => l.ClaimId).OnDelete(DeleteBehavior.Cascade);
        b.HasMany(c => c.InsuredItems).WithOne().HasForeignKey(i => i.ClaimId).OnDelete(DeleteBehavior.Cascade);
        b.HasMany(c => c.Parties).WithOne().HasForeignKey(p => p.ClaimId).OnDelete(DeleteBehavior.Cascade);
        b.HasMany(c => c.ReserveTransactions).WithOne().HasForeignKey(r => r.ClaimId).OnDelete(DeleteBehavior.Cascade);
        b.HasMany(c => c.Payments).WithOne().HasForeignKey(p => p.ClaimId).OnDelete(DeleteBehavior.Cascade);
        b.HasMany(c => c.Documents).WithOne().HasForeignKey(d => d.ClaimId).OnDelete(DeleteBehavior.Cascade);
        b.HasMany(c => c.Notes).WithOne().HasForeignKey(n => n.ClaimId).OnDelete(DeleteBehavior.Cascade);
        b.HasMany(c => c.RepairAssignments).WithOne().HasForeignKey(a => a.ClaimId).OnDelete(DeleteBehavior.Cascade);
        b.HasMany(c => c.Messages).WithOne().HasForeignKey(m => m.ClaimId).OnDelete(DeleteBehavior.Cascade);

        // Caseload: "my claims, pending with me, by status".
        b.HasIndex(c => new { c.AssignedAdjusterId, c.PendingWith, c.Status });
        // SLA monitoring over open claims only.
        b.HasIndex(c => c.SlaDueAt).HasFilter("\"closed_at\" IS NULL");
        b.HasIndex(c => new { c.MarketCode, c.LineOfBusiness });
    }
}

internal sealed class LossEventConfiguration : IEntityTypeConfiguration<LossEvent>
{
    public void Configure(EntityTypeBuilder<LossEvent> b)
    {
        b.ToTable("loss_events");
        b.HasKey(l => l.ClaimId);
        b.Property(l => l.Description).HasMaxLength(4000);
        b.Property(l => l.PoliceReportRef).HasMaxLength(100);
        b.OwnsOne(l => l.Location, a => a.ToJson());
    }
}

internal sealed class InsuredItemConfiguration : IEntityTypeConfiguration<InsuredItem>
{
    public void Configure(EntityTypeBuilder<InsuredItem> b)
    {
        b.ToTable("insured_items");
        b.HasKey(i => i.Id);
        b.Property(i => i.Description).HasMaxLength(500);
        b.OwnsOne(i => i.Vehicle, v => v.ToJson());
        b.OwnsOne(i => i.Property, p =>
        {
            p.ToJson();
            p.OwnsOne(x => x.Address);
        });
    }
}

internal sealed class ClaimPartyConfiguration : IEntityTypeConfiguration<ClaimParty>
{
    public void Configure(EntityTypeBuilder<ClaimParty> b)
    {
        b.ToTable("claim_parties");
        b.HasKey(p => p.Id);
        b.Property(p => p.Name).HasMaxLength(200);
        b.OwnsOne(p => p.Contact, c => c.ToJson());
    }
}

internal sealed class ClaimNoteConfiguration : IEntityTypeConfiguration<ClaimNote>
{
    public void Configure(EntityTypeBuilder<ClaimNote> b)
    {
        b.ToTable("claim_notes");
        b.HasKey(n => n.Id);
        b.Property(n => n.Body).HasMaxLength(4000);
        b.HasOne(n => n.CreatedBy).WithMany().HasForeignKey(n => n.CreatedById).OnDelete(DeleteBehavior.Restrict);
        b.HasIndex(n => new { n.ClaimId, n.CreatedAt });
    }
}
