using Claims.Models.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Claims.Api.Infrastructure.Persistence.Configurations;

internal sealed class PolicyholderConfiguration : IEntityTypeConfiguration<Policyholder>
{
    public void Configure(EntityTypeBuilder<Policyholder> b)
    {
        b.ToTable("policyholders");
        b.HasKey(p => p.Id);
        b.Property(p => p.FullName).HasMaxLength(200);
        b.Property(p => p.Email).HasMaxLength(320);
        b.Property(p => p.Phone).HasMaxLength(50);
        b.OwnsOne(p => p.Address, a => a.ToJson());
        // Fuzzy search by name from the caseload.
        b.HasIndex(p => p.FullName, "ix_policyholders_full_name_trgm").HasMethod("gin").HasOperators("gin_trgm_ops");
    }
}

internal sealed class PolicyConfiguration : IEntityTypeConfiguration<Policy>
{
    public void Configure(EntityTypeBuilder<Policy> b)
    {
        b.ToTable("policies");
        b.HasKey(p => p.Id);
        b.Property(p => p.PolicyNumber).HasMaxLength(40);
        b.HasIndex(p => p.PolicyNumber).IsUnique();
        b.Property(p => p.MarketCode).HasMaxLength(8);
        b.Property(p => p.Currency).HasMaxLength(3).IsFixedLength();
        b.HasOne(p => p.Policyholder).WithMany(h => h.Policies).HasForeignKey(p => p.PolicyholderId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<Market>().WithMany().HasForeignKey(p => p.MarketCode).OnDelete(DeleteBehavior.Restrict);
        b.OwnsMany(p => p.Coverages, c => c.ToJson());
    }
}
