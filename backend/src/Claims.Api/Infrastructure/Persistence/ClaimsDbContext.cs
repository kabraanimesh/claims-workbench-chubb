using Claims.Api.Application.Interfaces;
using Claims.Models.Entities;
using Claims.Models.Views;
using Microsoft.EntityFrameworkCore;

namespace Claims.Api.Infrastructure.Persistence;

/// <summary>
/// EF Core context over the Claims.Models entities (code-first). Mapping lives in Configurations/;
/// entities stay attribute-free (ADR 0013).
/// </summary>
public class ClaimsDbContext(DbContextOptions<ClaimsDbContext> options) : DbContext(options)
{
    public DbSet<Market> Markets => Set<Market>();
    public DbSet<User> Users => Set<User>();
    public DbSet<Policyholder> Policyholders => Set<Policyholder>();
    public DbSet<Policy> Policies => Set<Policy>();
    public DbSet<Claim> Claims => Set<Claim>();
    public DbSet<LossEvent> LossEvents => Set<LossEvent>();
    public DbSet<InsuredItem> InsuredItems => Set<InsuredItem>();
    public DbSet<ClaimParty> ClaimParties => Set<ClaimParty>();
    public DbSet<ReserveTransaction> ReserveTransactions => Set<ReserveTransaction>();
    public DbSet<Payment> Payments => Set<Payment>();
    public DbSet<Document> Documents => Set<Document>();
    public DbSet<ClaimNote> ClaimNotes => Set<ClaimNote>();
    public DbSet<Repairer> Repairers => Set<Repairer>();
    public DbSet<RepairAssignment> RepairAssignments => Set<RepairAssignment>();
    public DbSet<Message> Messages => Set<Message>();
    public DbSet<MessageDeliveryAttempt> MessageDeliveryAttempts => Set<MessageDeliveryAttempt>();
    public DbSet<Notification> Notifications => Set<Notification>();
    public DbSet<AuditLogEntry> AuditLog => Set<AuditLogEntry>();
    public DbSet<OutboxMessage> OutboxMessages => Set<OutboxMessage>();
    public DbSet<ClaimFinancialSummary> ClaimFinancials => Set<ClaimFinancialSummary>();

    /// <summary>Business intent for the audit rows of the next save (set by the unit of work).</summary>
    internal AuditInfo? PendingAudit { get; set; }

    /// <summary>Seeder writes synthetic history itself and turns automatic auditing off.</summary>
    internal bool AuditSuppressed { get; set; }

    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
    {
        ArgumentNullException.ThrowIfNull(configurationBuilder);

        // Enums as readable text (check constraints added in OnModelCreating).
        foreach (var enumType in typeof(Models.AssemblyMarker).Assembly.GetTypes().Where(t => t.IsEnum))
        {
            configurationBuilder.Properties(enumType).HaveConversion<string>().HaveMaxLength(40);
        }

        configurationBuilder.Properties<decimal>().HavePrecision(18, 2);
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        ArgumentNullException.ThrowIfNull(modelBuilder);

        modelBuilder.HasPostgresExtension("pg_trgm");
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(ClaimsDbContext).Assembly);
        EnumCheckConstraints.Apply(modelBuilder);
    }
}
