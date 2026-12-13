using Claims.Api.IntegrationTests.Infrastructure;
using Claims.Api.Application.Common;
using Claims.Api.Application.Interfaces;
using Claims.Api.Domain.Events;
using Claims.Api.Infrastructure.Persistence;
using Claims.Api.Infrastructure.Persistence.Seeding;
using Claims.Models.Entities;
using Claims.Models.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;

namespace Claims.Api.IntegrationTests.Persistence;

[Collection(PostgresDatabase.Name)]
public class PersistenceTests(PostgresFixture fixture)
{
    [Fact]
    public async Task Saving_a_change_writes_an_audit_row_in_the_same_transaction_and_bumps_the_version()
    {
        var (claimId, adjusterId, version) = await PickClaimAsync(ClaimStatus.Registered);
        var actor = new TestRequestContext(adjusterId);

        await using (var services = fixture.BuildServices(actor))
        await using (var scope = services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ClaimsDbContext>();
            var claim = await db.Claims.SingleAsync(c => c.Id == claimId);
            claim.Priority = claim.Priority == ClaimPriority.Urgent ? ClaimPriority.Low : ClaimPriority.Urgent;
            await scope.ServiceProvider.GetRequiredService<IUnitOfWork>()
                .SaveChangesAsync(new AuditInfo("ClaimPriorityChanged", "Vulnerable customer"));
        }

        await using var verify = await OpenAsync();
        var audit = await verify.AuditLog.SingleAsync(a => a.ClaimId == claimId && a.Action == "ClaimPriorityChanged");
        Assert.Equal(adjusterId, audit.ActorId);
        Assert.Equal("Adjuster", audit.ActorRole);
        Assert.Equal("Vulnerable customer", audit.Reason);
        Assert.Equal(actor.CorrelationId, audit.CorrelationId);
        Assert.Contains("\"Priority\"", audit.Before, StringComparison.Ordinal);
        Assert.Contains("\"Priority\"", audit.After, StringComparison.Ordinal);
        Assert.DoesNotContain("UpdatedAt", audit.After, StringComparison.Ordinal); // noise fields are not logged

        var reloaded = await verify.Claims.SingleAsync(c => c.Id == claimId);
        Assert.Equal(version + 1, reloaded.Version);
    }

    [Fact]
    public async Task A_stale_version_is_rejected_and_nothing_from_that_save_is_written()
    {
        var (claimId, adjusterId, _) = await PickClaimAsync(ClaimStatus.AwaitingInfo);
        var actor = new TestRequestContext(adjusterId);
        await using var services = fixture.BuildServices(actor);

        // Two adjusters open the same claim.
        await using var first = services.CreateAsyncScope();
        await using var second = services.CreateAsyncScope();
        var firstDb = first.ServiceProvider.GetRequiredService<ClaimsDbContext>();
        var secondDb = second.ServiceProvider.GetRequiredService<ClaimsDbContext>();
        var firstCopy = await firstDb.Claims.SingleAsync(c => c.Id == claimId);
        var secondCopy = await secondDb.Claims.SingleAsync(c => c.Id == claimId);

        // The second one saves first.
        secondCopy.Priority = ClaimPriority.High;
        await second.ServiceProvider.GetRequiredService<IUnitOfWork>().SaveChangesAsync();

        // The first one's save — business change + outbox event — must fail as a whole.
        firstCopy.Priority = ClaimPriority.Low;
        first.ServiceProvider.GetRequiredService<IOutbox>()
            .Enqueue(new ClaimStatusChanged(claimId, ClaimStatus.AwaitingInfo, ClaimStatus.InReview));

        await Assert.ThrowsAsync<ConcurrencyConflictException>(() =>
            first.ServiceProvider.GetRequiredService<IUnitOfWork>().SaveChangesAsync(new AuditInfo("StaleWrite")));

        await using var verify = await OpenAsync();
        Assert.Equal(ClaimPriority.High, (await verify.Claims.SingleAsync(c => c.Id == claimId)).Priority);
        Assert.False(await verify.AuditLog.AnyAsync(a => a.ClaimId == claimId && a.Action == "StaleWrite"));
        Assert.False(await verify.OutboxMessages.AnyAsync(o => o.CorrelationId == actor.CorrelationId));
    }

    [Fact]
    public async Task Outbox_rows_commit_with_the_business_change()
    {
        var (claimId, adjusterId, _) = await PickClaimAsync(ClaimStatus.Approved);
        var actor = new TestRequestContext(adjusterId);

        await using (var services = fixture.BuildServices(actor))
        await using (var scope = services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ClaimsDbContext>();
            var claim = await db.Claims.SingleAsync(c => c.Id == claimId);
            claim.Status = ClaimStatus.Settled;
            scope.ServiceProvider.GetRequiredService<IOutbox>().Enqueue(new ClaimStatusChanged(claimId, ClaimStatus.Approved, ClaimStatus.Settled));
            await scope.ServiceProvider.GetRequiredService<IUnitOfWork>().SaveChangesAsync(new AuditInfo("ClaimStatusChanged"));
        }

        await using var verify = await OpenAsync();
        var outbox = await verify.OutboxMessages.SingleAsync(o => o.CorrelationId == actor.CorrelationId);
        Assert.Equal(nameof(ClaimStatusChanged), outbox.Type);
        Assert.Null(outbox.ProcessedAt);
        Assert.Contains("Settled", outbox.Payload, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("UPDATE audit_log SET action = 'Tampered' WHERE id = (SELECT min(id) FROM audit_log)")]
    [InlineData("DELETE FROM audit_log WHERE id = (SELECT min(id) FROM audit_log)")]
    [InlineData("TRUNCATE audit_log")]
    public async Task The_audit_log_is_append_only(string sql)
    {
        await using var db = await OpenAsync();

        var error = await Assert.ThrowsAsync<PostgresException>(() => db.Database.ExecuteSqlRawAsync(sql));

        Assert.Contains("append-only", error.MessageText, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Seeded_data_respects_the_business_rules()
    {
        await using var db = await OpenAsync();

        Assert.Equal(300, await db.Claims.CountAsync());

        // Settled/closed claims carry no outstanding liability.
        var closedWithOutstanding = await db.ClaimFinancials
            .Where(f => f.Outstanding != 0)
            .Join(db.Claims.Where(c => c.Status == ClaimStatus.Closed), f => f.ClaimId, c => c.Id, (f, _) => f)
            .CountAsync();
        Assert.Equal(0, closedWithOutstanding);

        // Pending-with-supervisor ⇔ a reserve change awaits approval.
        var supervisorClaims = await db.Claims.Where(c => c.PendingWith == PendingWith.Supervisor).Select(c => c.Id).ToListAsync();
        var pendingReserveClaims = await db.ReserveTransactions.Where(r => r.Status == ReserveStatus.PendingApproval).Select(r => r.ClaimId).Distinct().ToListAsync();
        Assert.NotEmpty(supervisorClaims);
        Assert.Equal(supervisorClaims.Order(), pendingReserveClaims.Order());

        // Every claim has a history starting with its registration.
        var registered = await db.AuditLog.Where(a => a.Action == "ClaimRegistered").Select(a => a.ClaimId).Distinct().CountAsync();
        Assert.Equal(300, registered);
    }

    [Fact]
    public async Task Initialization_is_idempotent()
    {
        await using var services = fixture.BuildServices();
        await using var scope = services.CreateAsyncScope();

        await scope.ServiceProvider.GetRequiredService<DatabaseInitializer>().InitializeAsync();

        await using var db = await OpenAsync();
        Assert.Equal(300, await db.Claims.CountAsync());
        Assert.Equal(6, await db.Markets.CountAsync());
    }

    private async Task<(Guid ClaimId, Guid AdjusterId, int Version)> PickClaimAsync(ClaimStatus status)
    {
        // Each test works on its own status so tests sharing the seeded database don't interfere.
        await using var db = await OpenAsync();
        var claim = await db.Claims.OrderBy(c => c.ClaimNumber).FirstAsync(c => c.Status == status);
        return (claim.Id, claim.AssignedAdjusterId, claim.Version);
    }

    private Task<ClaimsDbContext> OpenAsync()
    {
        var options = new DbContextOptionsBuilder<ClaimsDbContext>()
            .UseNpgsql(fixture.ConnectionString)
            .UseSnakeCaseNamingConvention()
            .Options;
        return Task.FromResult(new ClaimsDbContext(options));
    }
}
