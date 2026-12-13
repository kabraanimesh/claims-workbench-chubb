using Claims.Models.Entities;
using Claims.Models.Views;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Claims.Api.Infrastructure.Persistence.Configurations;

internal sealed class ReserveTransactionConfiguration : IEntityTypeConfiguration<ReserveTransaction>
{
    public void Configure(EntityTypeBuilder<ReserveTransaction> b)
    {
        b.ToTable("reserve_transactions");
        b.HasKey(r => r.Id);
        b.Property(r => r.Currency).HasMaxLength(3).IsFixedLength();
        b.Property(r => r.Reason).HasMaxLength(1000);
        b.Property(r => r.DecisionNote).HasMaxLength(1000);
        b.HasOne<User>().WithMany().HasForeignKey(r => r.RequestedById).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<User>().WithMany().HasForeignKey(r => r.DecidedById).OnDelete(DeleteBehavior.Restrict);
        b.HasIndex(r => new { r.ClaimId, r.Category });

        // At most one change awaiting approval per claim and category (ADR 0011).
        b.HasIndex(r => new { r.ClaimId, r.Category }, "ux_reserve_transactions_one_pending_per_category")
            .IsUnique()
            .HasFilter("\"status\" = 'PendingApproval'");
    }
}

internal sealed class PaymentConfiguration : IEntityTypeConfiguration<Payment>
{
    public void Configure(EntityTypeBuilder<Payment> b)
    {
        b.ToTable("payments");
        b.HasKey(p => p.Id);
        b.Property(p => p.Currency).HasMaxLength(3).IsFixedLength();
        b.Property(p => p.Payee).HasMaxLength(200);
        b.Property(p => p.Reference).HasMaxLength(100);
        b.HasIndex(p => p.ClaimId);
    }
}

internal sealed class ClaimFinancialSummaryConfiguration : IEntityTypeConfiguration<ClaimFinancialSummary>
{
    public void Configure(EntityTypeBuilder<ClaimFinancialSummary> b)
    {
        // Created by raw SQL in the migrations; read-only.
        b.HasNoKey().ToView("claim_financials");
    }
}
