using Claims.Models.Entities;
using Claims.Models.Enums;

namespace Claims.UnitTests.Application.Fakes;

internal static class TestData
{
    public static readonly Market Gb = new() { Code = "GB", Name = "United Kingdom", CurrencyCode = "GBP", TimeZone = "Europe/London" };

    public static User Supervisor(decimal limit = 250_000m, string market = "GB") => new()
    {
        Username = $"sup.{Guid.NewGuid():N}", DisplayName = "Sam Supervisor", Email = "sam@example.com", PasswordHash = "hash",
        Role = UserRole.Supervisor, MarketCode = market, Market = Gb, ReserveAuthorityLimit = limit,
    };

    public static User Adjuster(User? supervisor = null, decimal limit = 25_000m, string market = "GB") => new()
    {
        Username = $"adj.{Guid.NewGuid():N}", DisplayName = "Alex Adjuster", Email = "alex@example.com", PasswordHash = "hash",
        Role = UserRole.Adjuster, MarketCode = market, Market = Gb, ReserveAuthorityLimit = limit,
        SupervisorId = supervisor?.Id, Supervisor = supervisor,
    };

    public static Claim Claim(User adjuster, ClaimStatus status = ClaimStatus.InReview, PendingWith pendingWith = PendingWith.Adjuster, int version = 3)
    {
        var holder = new Policyholder { FullName = "Pat Policyholder", Kind = PolicyholderKind.Person };
        var policy = new Policy
        {
            PolicyNumber = "POL-GB-M1", PolicyholderId = holder.Id, Policyholder = holder, MarketCode = adjuster.MarketCode,
            Currency = "GBP", SumInsured = 20_000m, Excess = 250m, Status = PolicyStatus.Active,
        };
        return new Claim
        {
            ClaimNumber = "CLM-GB-2026-00001", SourceSystem = "Portal", ExternalReference = "EXT-1", MarketCode = adjuster.MarketCode,
            Currency = "GBP", Status = status, PendingWith = pendingWith, Priority = ClaimPriority.Normal,
            AssignedAdjusterId = adjuster.Id, AssignedAdjuster = adjuster, PolicyId = policy.Id, Policy = policy,
            ReportedAt = new DateTimeOffset(2026, 11, 1, 0, 0, 0, TimeSpan.Zero),
            SlaDueAt = new DateTimeOffset(2026, 11, 11, 0, 0, 0, TimeSpan.Zero),
            Version = version,
        };
    }

    public static ReserveTransaction Reserve(Claim claim, User requestedBy, decimal delta, ReserveStatus status = ReserveStatus.Approved,
        ReserveCategory category = ReserveCategory.OwnDamage)
    {
        var resulting = claim.ReserveTransactions.Where(r => r.Category == category && r.Status == ReserveStatus.Approved).Sum(r => r.AmountDelta) + delta;
        var row = new ReserveTransaction
        {
            ClaimId = claim.Id, Category = category, AmountDelta = delta, ResultingAmount = resulting, Currency = claim.Currency,
            Reason = "test", Status = status, RequestedById = requestedBy.Id,
        };
        claim.ReserveTransactions.Add(row);
        return row;
    }
}
