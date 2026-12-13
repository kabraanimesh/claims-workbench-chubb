using Claims.Models.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Claims.Api.Infrastructure.Persistence.Configurations;

internal sealed class MarketConfiguration : IEntityTypeConfiguration<Market>
{
    public void Configure(EntityTypeBuilder<Market> b)
    {
        b.ToTable("markets");
        b.HasKey(m => m.Code);
        b.Property(m => m.Code).HasMaxLength(8);
        b.Property(m => m.Name).HasMaxLength(100);
        b.Property(m => m.CurrencyCode).HasMaxLength(3).IsFixedLength();
        b.Property(m => m.TimeZone).HasMaxLength(64);
    }
}

internal sealed class UserConfiguration : IEntityTypeConfiguration<User>
{
    public void Configure(EntityTypeBuilder<User> b)
    {
        b.ToTable("users");
        b.HasKey(u => u.Id);
        b.Property(u => u.Username).HasMaxLength(100);
        b.HasIndex(u => u.Username).IsUnique();
        b.Property(u => u.DisplayName).HasMaxLength(200);
        b.Property(u => u.Email).HasMaxLength(320);
        b.Property(u => u.PasswordHash).HasMaxLength(500);
        b.Property(u => u.MarketCode).HasMaxLength(8);
        b.HasOne(u => u.Market).WithMany().HasForeignKey(u => u.MarketCode).OnDelete(DeleteBehavior.Restrict);
        b.HasOne(u => u.Supervisor).WithMany().HasForeignKey(u => u.SupervisorId).OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class RepairerConfiguration : IEntityTypeConfiguration<Repairer>
{
    public void Configure(EntityTypeBuilder<Repairer> b)
    {
        b.ToTable("repairers");
        b.HasKey(r => r.Id);
        b.Property(r => r.Name).HasMaxLength(200);
        b.Property(r => r.MarketCode).HasMaxLength(8);
        b.Property(r => r.Email).HasMaxLength(320);
        b.Property(r => r.Phone).HasMaxLength(50);
        b.Property(r => r.Rating).HasPrecision(2, 1);
        b.HasOne<Market>().WithMany().HasForeignKey(r => r.MarketCode).OnDelete(DeleteBehavior.Restrict);
        b.HasIndex(r => new { r.MarketCode, r.Specialism });
    }
}
