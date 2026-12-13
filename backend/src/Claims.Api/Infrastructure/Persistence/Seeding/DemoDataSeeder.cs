using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using Bogus;
using Claims.Api.Domain.Rules;
using Claims.Models.Entities;
using Claims.Models.Enums;
using Claims.Models.Values;
using Microsoft.AspNetCore.Identity;
using static Claims.Api.Infrastructure.Persistence.Seeding.SeedCatalog;

namespace Claims.Api.Infrastructure.Persistence.Seeding;

/// <summary>
/// Deterministic demo data (fixed random seed; dates relative to "now" so SLAs stay meaningful).
/// Writes a synthetic but consistent history into the audit log so every claim has a believable timeline.
/// Documents are seeded in phase 6, once object storage is wired up.
/// </summary>
internal sealed class DemoDataSeeder(ClaimsDbContext db)
{
    public const int RandomSeed = 20261213;

    /// <summary>Shared password for all seeded demo users (local development only; documented in README).</summary>
    public const string DemoPassword = "Workbench!2026";

    private const int ClaimCount = 300;
    private const int MaxPendingApprovals = 25;

    private static readonly JsonSerializerOptions Json = new() { Converters = { new JsonStringEnumConverter() } };
    private static readonly int[] MotorExcesses = [250, 500, 750];
    private static readonly int[] PropertyExcesses = [250, 500, 1000];

    private readonly Random _rng = new(RandomSeed);
    private readonly DateTimeOffset _now = new(DateTimeOffset.UtcNow.Ticks - DateTimeOffset.UtcNow.Ticks % TimeSpan.TicksPerMinute, TimeSpan.Zero);
    private readonly List<AuditLogEntry> _audit = [];
    private readonly Dictionary<string, Faker> _fakers = [];
    private readonly Dictionary<string, MarketSeed> _marketSeeds = Markets.ToDictionary(m => m.Code);
    private int _pendingApprovals;

    public async Task<string> SeedAsync(CancellationToken cancellationToken)
    {
        db.AuditSuppressed = true;
        try
        {
            for (var i = 0; i < Markets.Length; i++)
            {
                _fakers[Markets[i].Code] = new Faker(Markets[i].Locale) { Random = new Randomizer(RandomSeed + i) };
            }

            db.Markets.AddRange(Markets.Select(m => new Market { Code = m.Code, Name = m.Name, CurrencyCode = m.Currency, TimeZone = m.TimeZone }));
            var (adjusters, supervisorsByMarket) = SeedUsers();
            var repairers = SeedRepairers();
            var claims = Enumerable.Range(0, ClaimCount).Select(i => SeedClaim(i, adjusters[i % adjusters.Count], supervisorsByMarket, repairers)).ToList();
            db.AuditLog.AddRange(_audit);

            await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

            return string.Create(CultureInfo.InvariantCulture,
                $"{Markets.Length} markets, {adjusters.Count + supervisorsByMarket.Values.Distinct().Count()} users, {repairers.Count} repairers, " +
                $"{claims.Count} claims, {claims.Sum(c => c.ReserveTransactions.Count)} reserve rows, {_pendingApprovals} pending approvals, " +
                $"{claims.Sum(c => c.Messages.Count)} messages, {_audit.Count} audit rows");
        }
        finally
        {
            db.AuditSuppressed = false;
        }
    }

    // ------------------------------------------------------------------ users & partners

    private (List<User> Adjusters, Dictionary<string, User> SupervisorsByMarket) SeedUsers()
    {
        var hasher = new PasswordHasher<User>();
        var supervisorsByMarket = new Dictionary<string, User>();
        var adjusters = new List<User>();

        foreach (var (username, markets) in Supervisors)
        {
            var home = _marketSeeds[markets[0]];
            var supervisor = NewUser(username, home, UserRole.Supervisor, RoundTo(250_000m * home.CurrencyFactor, 1000), null, hasher);
            foreach (var code in markets) supervisorsByMarket[code] = supervisor;
        }

        foreach (var market in Markets)
        {
            for (var n = 1; n <= 2; n++)
            {
                var limit = RoundTo((n == 1 ? 25_000m : 10_000m) * market.CurrencyFactor, 1000);
                var username = $"{market.Code.ToLowerInvariant()}.adjuster{n}";
                adjusters.Add(NewUser(username, market, UserRole.Adjuster, limit, supervisorsByMarket[market.Code].Id, hasher));
            }
        }

        return (adjusters, supervisorsByMarket);
    }

    private User NewUser(string username, MarketSeed market, UserRole role, decimal limit, Guid? supervisorId, PasswordHasher<User> hasher)
    {
        var f = _fakers[market.Code];
        var first = f.Name.FirstName();
        var last = f.Name.LastName();
        var user = new User
        {
            Username = username,
            DisplayName = $"{first} {last}",
            Email = $"{Slug(first)}.{Slug(last)}@example.com",
            PasswordHash = string.Empty,
            Role = role,
            MarketCode = market.Code,
            ReserveAuthorityLimit = limit,
            SupervisorId = supervisorId,
            CreatedAt = _now.AddDays(-400),
        };
        user.PasswordHash = hasher.HashPassword(user, DemoPassword);
        db.Users.Add(user);
        return user;
    }

    private List<Repairer> SeedRepairers()
    {
        RepairerSpecialism[] mix = [RepairerSpecialism.Motor, RepairerSpecialism.Motor, RepairerSpecialism.Motor, RepairerSpecialism.Motor,
                                    RepairerSpecialism.Property, RepairerSpecialism.Property, RepairerSpecialism.Both];
        var repairers = new List<Repairer>();
        foreach (var market in Markets)
        {
            var f = _fakers[market.Code];
            foreach (var specialism in mix)
            {
                var suffix = specialism switch
                {
                    RepairerSpecialism.Motor => Pick(["Motors", "Body Repairs", "Accident Repair Centre", "Autos"]),
                    RepairerSpecialism.Property => Pick(["Building Services", "Restoration", "Property Repairs"]),
                    _ => "Repair Group",
                };
                var name = $"{f.Name.LastName()} {suffix}";
                repairers.Add(new Repairer
                {
                    Name = name,
                    Specialism = specialism,
                    MarketCode = market.Code,
                    Email = $"claims@{Slug(name)}.example.com",
                    Phone = f.Phone.PhoneNumber(),
                    Rating = Math.Round((decimal)(3.0 + _rng.NextDouble() * 2.0), 1),
                });
            }
        }
        db.Repairers.AddRange(repairers);
        return repairers;
    }

    // ------------------------------------------------------------------ claims

    private Claim SeedClaim(int index, User adjuster, Dictionary<string, User> supervisorsByMarket, List<Repairer> repairers)
    {
        var market = _marketSeeds[adjuster.MarketCode];
        var f = _fakers[market.Code];
        var lob = Chance(0.6) ? LineOfBusiness.Motor : LineOfBusiness.Property;
        var status = Weighted((ClaimStatus.Registered, 12), (ClaimStatus.InReview, 30), (ClaimStatus.AwaitingInfo, 15),
                              (ClaimStatus.Approved, 10), (ClaimStatus.Settled, 8), (ClaimStatus.Declined, 7), (ClaimStatus.Closed, 18));
        var declinedPath = status == ClaimStatus.Declined || (status == ClaimStatus.Closed && Chance(0.25));
        var priority = Weighted((ClaimPriority.Low, 15), (ClaimPriority.Normal, 50), (ClaimPriority.High, 25), (ClaimPriority.Urgent, 10));

        var (minAge, maxAge) = status switch
        {
            ClaimStatus.Registered => (0, 5),
            ClaimStatus.InReview or ClaimStatus.AwaitingInfo => (2, 40),
            ClaimStatus.Approved => (10, 60),
            ClaimStatus.Settled => (20, 120),
            ClaimStatus.Declined => (5, 60),
            _ => (30, 400),
        };
        var reportedAt = _now.AddMinutes(-_rng.Next(minAge * 1440, maxAge * 1440 + 1));
        var isFinished = status is ClaimStatus.Closed;
        var end = isFinished
            ? Min(reportedAt.AddDays(_rng.Next(10, 45)), _now.AddDays(-1))
            : Min(Max(reportedAt.AddMinutes(30), _now.AddMinutes(-_rng.Next(5, 48 * 60))), _now);

        // Policyholder & policy
        var policyholder = NewPolicyholder(f, market);
        var policy = NewPolicy(index, market, lob, policyholder, reportedAt);

        var source = Pick(SourceSystems);
        var claim = new Claim
        {
            ClaimNumber = string.Create(CultureInfo.InvariantCulture, $"CLM-{market.Code}-{reportedAt.Year}-{index + 1:00000}"),
            SourceSystem = source,
            ExternalReference = string.Create(CultureInfo.InvariantCulture, $"{source[..3].ToUpperInvariant()}-{f.Random.AlphaNumeric(8).ToUpperInvariant()}-{index + 1:00000}"),
            PolicyId = policy.Id,
            MarketCode = market.Code,
            LineOfBusiness = lob,
            Currency = market.Currency,
            Status = ClaimStatus.Registered,
            PendingWith = PendingWith.Adjuster,
            Priority = priority,
            AssignedAdjusterId = adjuster.Id,
            ReportedAt = reportedAt,
            SlaDueAt = SlaPolicy.DueAt(priority, reportedAt),
            CreatedAt = reportedAt,
        };

        claim.LossEvent = NewLossEvent(f, claim, lob, policyholder, reportedAt);
        claim.InsuredItems.Add(NewInsuredItem(f, claim, lob, policyholder));
        AddParties(f, claim, lob, policyholder);

        Audit(reportedAt, null, "ClaimRegistered", nameof(Claim), claim.Id.ToString(), claim,
            after: new { claim.ClaimNumber, Status = ClaimStatus.Registered, claim.Priority, claim.SourceSystem, claim.ExternalReference });

        // Lifecycle path to the current status, with timestamps between reportedAt and end.
        var path = PathTo(status, declinedPath);
        var times = SpreadTimes(reportedAt, end, path.Count);
        var firstReviewAt = (DateTimeOffset?)null;
        var lastActivity = reportedAt;
        var pendingWith = PendingWith.Adjuster;
        var previous = ClaimStatus.Registered;
        var reserves = new Dictionary<ReserveCategory, decimal>();
        var supervisor = supervisorsByMarket[market.Code];

        for (var step = 0; step < path.Count; step++)
        {
            var next = path[step];
            var at = times[step];
            var nextPendingWith = next == ClaimStatus.AwaitingInfo ? PendingWith.Claimant : PendingWith.Adjuster;
            var reason = next switch
            {
                ClaimStatus.AwaitingInfo => Pick(AwaitingInfoReasons),
                ClaimStatus.Declined => Pick(DeclineReasons),
                _ => null,
            };

            Audit(at, adjuster, "ClaimStatusChanged", nameof(Claim), claim.Id.ToString(), claim,
                before: new { Status = previous, PendingWith = pendingWith },
                after: new { Status = next, PendingWith = nextPendingWith },
                reason: reason);

            if (next == ClaimStatus.InReview && firstReviewAt is null)
            {
                firstReviewAt = at;
                SeedInitialReserves(claim, adjuster, supervisor, lob, market, reserves, at, end);
            }
            if (next == ClaimStatus.Declined)
            {
                ReleaseReserves(claim, adjuster, reserves, at);
            }
            if (next == ClaimStatus.Closed)
            {
                claim.ClosedAt = at;
            }

            previous = next;
            pendingWith = nextPendingWith;
            lastActivity = Max(lastActivity, at);
            claim.Version++;
        }

        claim.Status = status;
        // SLA = "next action due": the clock restarts at every status change (SlaPolicy).
        claim.SlaDueAt = SlaPolicy.DueAt(priority, path.Count > 0 ? times[^1] : reportedAt);
        claim.PendingWith = pendingWith;

        // Repairer assignment and messages (not for declined claims).
        RepairAssignment? assignment = null;
        if (firstReviewAt is { } reviewStart && !declinedPath && Chance(lob == LineOfBusiness.Motor ? 0.7 : 0.4))
        {
            assignment = SeedAssignment(claim, adjuster, lob, status, repairers, reserves, reviewStart, end);
            lastActivity = Max(lastActivity, SeedMessages(claim, adjuster, assignment, end));
        }

        // Payments: part-paid when approved, fully paid once settled.
        if (!declinedPath && status is ClaimStatus.Approved or ClaimStatus.Settled or ClaimStatus.Closed)
        {
            SeedPayments(claim, adjuster, policyholder, assignment, reserves, status, end);
        }

        // Some open claims have a reserve increase above the adjuster's authority awaiting the supervisor.
        if (status == ClaimStatus.InReview && claim.PendingWith == PendingWith.Adjuster && reserves.Count > 0
            && _pendingApprovals < MaxPendingApprovals && Chance(0.4))
        {
            SeedPendingApproval(claim, adjuster, market, reserves, end);
            claim.PendingWith = PendingWith.Supervisor;
            _pendingApprovals++;
        }
        else if (status == ClaimStatus.InReview && assignment is { Status: AssignmentStatus.Assigned } && Chance(0.5))
        {
            claim.PendingWith = PendingWith.Repairer;
        }

        lastActivity = Max(lastActivity, SeedNotes(claim, adjuster, reportedAt, end));
        claim.UpdatedAt = Max(lastActivity, claim.ReserveTransactions.Select(r => r.RequestedAt).DefaultIfEmpty(reportedAt).Max());

        db.Claims.Add(claim);
        return claim;
    }

    private static List<ClaimStatus> PathTo(ClaimStatus status, bool declinedPath)
    {
        return status switch
        {
            ClaimStatus.Registered => [],
            ClaimStatus.InReview => [ClaimStatus.InReview],
            ClaimStatus.AwaitingInfo => [ClaimStatus.InReview, ClaimStatus.AwaitingInfo],
            ClaimStatus.Approved => [ClaimStatus.InReview, ClaimStatus.AwaitingInfo, ClaimStatus.InReview, ClaimStatus.Approved],
            ClaimStatus.Settled => [ClaimStatus.InReview, ClaimStatus.Approved, ClaimStatus.Settled],
            ClaimStatus.Declined => [ClaimStatus.InReview, ClaimStatus.Declined],
            _ when declinedPath => [ClaimStatus.InReview, ClaimStatus.Declined, ClaimStatus.Closed],
            _ => [ClaimStatus.InReview, ClaimStatus.Approved, ClaimStatus.Settled, ClaimStatus.Closed],
        };
    }

    private Policyholder NewPolicyholder(Faker f, MarketSeed market)
    {
        var isPerson = Chance(0.85);
        var name = isPerson ? $"{f.Name.FirstName()} {f.Name.LastName()}" : f.Company.CompanyName();
        var holder = new Policyholder
        {
            Kind = isPerson ? PolicyholderKind.Person : PolicyholderKind.Company,
            FullName = name,
            Email = $"{Slug(name)}@example.com",
            Phone = f.Phone.PhoneNumber(),
            Address = NewAddress(f, market),
        };
        db.Policyholders.Add(holder);
        return holder;
    }

    private Policy NewPolicy(int index, MarketSeed market, LineOfBusiness lob, Policyholder holder, DateTimeOffset reportedAt)
    {
        var from = DateOnly.FromDateTime(reportedAt.AddDays(-_rng.Next(30, 330)).UtcDateTime);
        var motor = lob == LineOfBusiness.Motor;
        var sumInsured = RoundTo((motor ? _rng.Next(8_000, 60_000) : _rng.Next(150_000, 900_000)) * market.CurrencyFactor, 500);
        var excess = RoundTo(Pick(motor ? MotorExcesses : PropertyExcesses) * market.CurrencyFactor, 50);
        var policy = new Policy
        {
            PolicyNumber = string.Create(CultureInfo.InvariantCulture, $"POL-{market.Code}-{(motor ? "M" : "P")}{100_000 + index}"),
            PolicyholderId = holder.Id,
            LineOfBusiness = lob,
            MarketCode = market.Code,
            EffectiveFrom = from,
            EffectiveTo = from.AddYears(1),
            SumInsured = sumInsured,
            Excess = excess,
            Currency = market.Currency,
            Status = PolicyStatus.Active,
            Coverages = motor
                ?
                [
                    new Coverage { Name = "Own damage", Limit = sumInsured, Excess = excess },
                    new Coverage { Name = "Third party property", Limit = RoundTo(1_000_000m * market.CurrencyFactor, 1000), Excess = 0 },
                    new Coverage { Name = "Windscreen", Limit = RoundTo(1_000m * market.CurrencyFactor, 50), Excess = RoundTo(100m * market.CurrencyFactor, 10) },
                ]
                :
                [
                    new Coverage { Name = "Buildings", Limit = sumInsured, Excess = excess },
                    new Coverage { Name = "Contents", Limit = RoundTo(sumInsured * 0.2m, 500), Excess = excess },
                    new Coverage { Name = "Accidental damage", Limit = RoundTo(5_000m * market.CurrencyFactor, 100), Excess = excess },
                ],
        };
        db.Policies.Add(policy);
        return policy;
    }

    private LossEvent NewLossEvent(Faker f, Claim claim, LineOfBusiness lob, Policyholder holder, DateTimeOffset reportedAt)
    {
        var cause = lob == LineOfBusiness.Motor
            ? Weighted((LossCause.Collision, 60), (LossCause.Theft, 12), (LossCause.Vandalism, 10), (LossCause.Fire, 4), (LossCause.Storm, 6), (LossCause.Flood, 3), (LossCause.Other, 5))
            : Weighted((LossCause.EscapeOfWater, 35), (LossCause.Storm, 22), (LossCause.Fire, 10), (LossCause.Flood, 10), (LossCause.Theft, 13), (LossCause.Vandalism, 5), (LossCause.Other, 5));

        var description = Pick((lob == LineOfBusiness.Motor ? MotorDescriptions : PropertyDescriptions)[cause]);

        return new LossEvent
        {
            ClaimId = claim.Id,
            OccurredAt = reportedAt.AddMinutes(-_rng.Next(30, 7 * 1440)),
            Cause = cause,
            Location = lob == LineOfBusiness.Property ? Clone(holder.Address) : NewAddress(f, _marketSeeds[claim.MarketCode]),
            Description = description,
            PoliceReportRef = cause is LossCause.Theft or LossCause.Vandalism || (cause == LossCause.Collision && Chance(0.4))
                ? string.Create(CultureInfo.InvariantCulture, $"PR-{_rng.Next(100_000, 999_999)}")
                : null,
        };
    }

    private InsuredItem NewInsuredItem(Faker f, Claim claim, LineOfBusiness lob, Policyholder holder)
    {
        if (lob == LineOfBusiness.Motor)
        {
            var (make, models) = Pick(Vehicles);
            var model = Pick(models);
            var year = _rng.Next(2012, 2026);
            return new InsuredItem
            {
                ClaimId = claim.Id,
                ItemType = InsuredItemType.Vehicle,
                Description = string.Create(CultureInfo.InvariantCulture, $"{year} {make} {model}"),
                Vehicle = new VehicleDetails
                {
                    Vin = f.Vehicle.Vin(),
                    RegistrationPlate = f.Random.Replace("??## ???").ToUpperInvariant(),
                    Make = make,
                    Model = model,
                    Year = year,
                    Mileage = _rng.Next(5_000, 140_000),
                },
            };
        }

        var building = Chance(0.7);
        return new InsuredItem
        {
            ClaimId = claim.Id,
            ItemType = building ? InsuredItemType.Building : InsuredItemType.Contents,
            Description = building ? $"Buildings at {holder.Address.Line1}" : "Home contents",
            Property = new PropertyDetails
            {
                Address = Clone(holder.Address),
                ConstructionType = Pick(ConstructionTypes),
                YearBuilt = _rng.Next(1900, 2021),
                Bedrooms = _rng.Next(1, 6),
            },
        };
    }

    private void AddParties(Faker f, Claim claim, LineOfBusiness lob, Policyholder holder)
    {
        var holderContact = new ContactDetails { Email = holder.Email, Phone = holder.Phone };
        claim.Parties.Add(new ClaimParty { ClaimId = claim.Id, Role = PartyRole.Policyholder, Name = holder.FullName, Contact = holderContact });

        if (lob == LineOfBusiness.Motor)
        {
            var driverName = holder.Kind == PolicyholderKind.Person && Chance(0.7) ? holder.FullName : $"{f.Name.FirstName()} {f.Name.LastName()}";
            claim.Parties.Add(new ClaimParty { ClaimId = claim.Id, Role = PartyRole.Driver, Name = driverName, Contact = new ContactDetails { Phone = f.Phone.PhoneNumber() } });
            if (Chance(0.4))
            {
                var name = $"{f.Name.FirstName()} {f.Name.LastName()}";
                claim.Parties.Add(new ClaimParty { ClaimId = claim.Id, Role = PartyRole.ThirdParty, Name = name, Contact = new ContactDetails { Email = $"{Slug(name)}@example.com", Phone = f.Phone.PhoneNumber() } });
            }
        }
        else if (Chance(0.1))
        {
            claim.Parties.Add(new ClaimParty { ClaimId = claim.Id, Role = PartyRole.Witness, Name = $"{f.Name.FirstName()} {f.Name.LastName()}", Contact = new ContactDetails { Phone = f.Phone.PhoneNumber() } });
        }
    }

    // ------------------------------------------------------------------ financials

    private void SeedInitialReserves(Claim claim, User adjuster, User supervisor, LineOfBusiness lob, MarketSeed market,
        Dictionary<ReserveCategory, decimal> reserves, DateTimeOffset reviewStart, DateTimeOffset end)
    {
        var categories = new List<(ReserveCategory Category, int Min, int Max)>();
        if (lob == LineOfBusiness.Motor)
        {
            categories.Add((ReserveCategory.OwnDamage, 1_500, 14_000));
            if (Chance(0.4)) categories.Add((ReserveCategory.ThirdPartyProperty, 1_000, 9_000));
            if (Chance(0.1)) categories.Add((ReserveCategory.ThirdPartyInjury, 5_000, 25_000));
        }
        else
        {
            categories.Add((ReserveCategory.PropertyDamage, 2_000, 30_000));
        }
        if (Chance(0.5)) categories.Add((ReserveCategory.Expenses, 150, 2_000));

        var at = Min(reviewStart.AddHours(_rng.Next(1, 20)), end);
        foreach (var (category, min, max) in categories)
        {
            var amount = RoundTo(_rng.Next(min, max) * market.CurrencyFactor, 10);
            var total = reserves.Values.Sum() + amount;
            // Historic reserves above the adjuster's authority were signed off by the supervisor.
            var decidedBy = total > adjuster.ReserveAuthorityLimit ? supervisor : null;
            AddReserve(claim, adjuster, category, amount, amount, "Initial reserve based on first notification", ReserveStatus.Approved, at, decidedBy);
            reserves[category] = amount;
        }

        if (Chance(0.3))
        {
            var category = categories[0].Category;
            var revised = RoundTo(reserves[category] * (decimal)(0.7 + _rng.NextDouble() * 0.6), 10);
            var revisedAt = Min(at.AddDays(_rng.Next(1, 6)), end);
            if (revised != reserves[category] && reserves.Values.Sum() - reserves[category] + revised <= adjuster.ReserveAuthorityLimit)
            {
                AddReserve(claim, adjuster, category, revised - reserves[category], revised, "Revised after repair estimate", ReserveStatus.Approved, revisedAt, null);
                reserves[category] = revised;
            }
        }
    }

    private void ReleaseReserves(Claim claim, User adjuster, Dictionary<ReserveCategory, decimal> reserves, DateTimeOffset at)
    {
        foreach (var (category, amount) in reserves.ToList())
        {
            AddReserve(claim, adjuster, category, -amount, 0, "Claim declined — reserve released", ReserveStatus.Approved, at, null);
            reserves[category] = 0;
        }
    }

    private void SeedPendingApproval(Claim claim, User adjuster, MarketSeed market, Dictionary<ReserveCategory, decimal> reserves, DateTimeOffset end)
    {
        var category = reserves.Keys.First();
        var headroom = adjuster.ReserveAuthorityLimit - reserves.Values.Sum();
        var newAmount = reserves[category] + Math.Max(headroom, 0) + RoundTo(_rng.Next(1_000, 15_000) * market.CurrencyFactor, 10);
        var at = Max(end.AddHours(-_rng.Next(1, 30)), claim.ReportedAt.AddHours(1));
        AddReserve(claim, adjuster, category, newAmount - reserves[category], newAmount,
            "Repair estimate received is higher than the initial reserve", ReserveStatus.PendingApproval, at, null);
    }

    private void AddReserve(Claim claim, User adjuster, ReserveCategory category, decimal delta, decimal resulting, string reason,
        ReserveStatus status, DateTimeOffset at, User? decidedBy)
    {
        var row = new ReserveTransaction
        {
            ClaimId = claim.Id,
            Category = category,
            AmountDelta = delta,
            ResultingAmount = resulting,
            Currency = claim.Currency,
            Reason = reason,
            Status = status,
            RequestedById = adjuster.Id,
            RequestedAt = at,
            DecidedById = decidedBy?.Id,
            DecidedAt = decidedBy is null ? null : at.AddHours(4),
            DecisionNote = decidedBy is null ? null : "Approved — estimate reviewed",
        };
        claim.ReserveTransactions.Add(row);

        var action = status == ReserveStatus.PendingApproval ? "ReserveChangeRequested" : "ReserveSet";
        Audit(at, adjuster, action, nameof(ReserveTransaction), row.Id.ToString(), claim,
            after: new { row.Category, row.AmountDelta, row.ResultingAmount, row.Status }, reason: reason);
        if (decidedBy is not null)
        {
            Audit(at.AddHours(4), decidedBy, "ReserveApproved", nameof(ReserveTransaction), row.Id.ToString(), claim,
                before: new { Status = ReserveStatus.PendingApproval }, after: new { Status = ReserveStatus.Approved }, reason: row.DecisionNote);
        }
    }

    private void SeedPayments(Claim claim, User adjuster, Policyholder holder, RepairAssignment? assignment,
        Dictionary<ReserveCategory, decimal> reserves, ClaimStatus status, DateTimeOffset end)
    {
        var fullyPaid = status is ClaimStatus.Settled or ClaimStatus.Closed;
        foreach (var (category, reserve) in reserves)
        {
            if (reserve <= 0) continue;
            if (!fullyPaid && (category == ReserveCategory.Expenses || Chance(0.5))) continue;

            var amount = fullyPaid ? reserve : RoundTo(reserve * (decimal)(0.3 + _rng.NextDouble() * 0.5), 10);
            var payee = category switch
            {
                ReserveCategory.Expenses => "Loss adjusting fees",
                ReserveCategory.OwnDamage or ReserveCategory.PropertyDamage when assignment?.Repairer is { } r => r.Name,
                _ => holder.FullName,
            };
            var paidAt = Max(end.AddHours(-_rng.Next(2, 72)), claim.ReportedAt.AddHours(2));
            var payment = new Payment
            {
                ClaimId = claim.Id,
                Category = category,
                Amount = amount,
                Currency = claim.Currency,
                Payee = payee,
                PaidAt = paidAt,
                Reference = string.Create(CultureInfo.InvariantCulture, $"PAY-{_rng.Next(1_000_000, 9_999_999)}"),
            };
            claim.Payments.Add(payment);
            Audit(paidAt, adjuster, "PaymentRecorded", nameof(Payment), payment.Id.ToString(), claim,
                after: new { payment.Category, payment.Amount, payment.Payee, payment.Reference });
        }
    }

    // ------------------------------------------------------------------ partners

    private RepairAssignment SeedAssignment(Claim claim, User adjuster, LineOfBusiness lob, ClaimStatus status, List<Repairer> repairers,
        Dictionary<ReserveCategory, decimal> reserves, DateTimeOffset reviewStart, DateTimeOffset end)
    {
        var wanted = lob == LineOfBusiness.Motor ? RepairerSpecialism.Motor : RepairerSpecialism.Property;
        var repairer = Pick(repairers.Where(r => r.MarketCode == claim.MarketCode && (r.Specialism == wanted || r.Specialism == RepairerSpecialism.Both)).ToList());
        var assignmentStatus = status switch
        {
            ClaimStatus.InReview or ClaimStatus.AwaitingInfo => Chance(0.5) ? AssignmentStatus.Assigned : AssignmentStatus.Accepted,
            ClaimStatus.Approved => AssignmentStatus.InProgress,
            _ => AssignmentStatus.Completed,
        };
        var mainReserve = reserves.Values.DefaultIfEmpty(0).Max();
        var assignment = new RepairAssignment
        {
            ClaimId = claim.Id,
            RepairerId = repairer.Id,
            Repairer = repairer,
            Status = assignmentStatus,
            EstimateAmount = assignmentStatus == AssignmentStatus.Assigned ? null : RoundTo(mainReserve * (decimal)(0.85 + _rng.NextDouble() * 0.3), 10),
            Currency = claim.Currency,
            AssignedById = adjuster.Id,
            AssignedAt = Min(reviewStart.AddHours(_rng.Next(2, 30)), end),
        };
        claim.RepairAssignments.Add(assignment);
        Audit(assignment.AssignedAt, adjuster, "RepairerAssigned", nameof(RepairAssignment), assignment.Id.ToString(), claim,
            after: new { RepairerName = repairer.Name, assignment.Status });
        return assignment;
    }

    private DateTimeOffset SeedMessages(Claim claim, User adjuster, RepairAssignment assignment, DateTimeOffset end)
    {
        var count = _rng.Next(1, 5);
        var times = SpreadTimes(assignment.AssignedAt, Max(end, assignment.AssignedAt.AddMinutes(count * 10)), count);
        var last = assignment.AssignedAt;

        for (var k = 0; k < count; k++)
        {
            var at = times[k];
            last = Max(last, at);
            var inbound = k > 0 && Chance(0.3);
            if (inbound)
            {
                var (subject, body) = Pick(InboundMessages);
                var reply = new Message
                {
                    ClaimId = claim.Id, AssignmentId = assignment.Id, Direction = MessageDirection.Inbound, Subject = subject, Body = body,
                    Status = MessageStatus.Delivered, CreatedAt = at, DeliveredAt = at,
                };
                claim.Messages.Add(reply);
                Audit(at, null, "RepairerMessageReceived", nameof(Message), reply.Id.ToString(), claim, after: new { reply.Subject });
                continue;
            }

            var template = OutboundMessages[Math.Min(k, OutboundMessages.Length - 1)];
            var message = new Message
            {
                ClaimId = claim.Id, AssignmentId = assignment.Id, Direction = MessageDirection.Outbound,
                Subject = template.Subject, Body = template.Body, CreatedById = adjuster.Id, CreatedAt = at,
                IdempotencyKey = $"seed-{claim.ClaimNumber}-{k}",
            };
            Audit(at, adjuster, "RepairerMessageQueued", nameof(Message), message.Id.ToString(), claim,
                after: new { message.Subject, Status = MessageStatus.Queued });

            var roll = _rng.NextDouble();
            var attempts = roll < 0.08 ? 5 : roll < 0.2 ? 2 : 1;
            var failed = attempts == 5;
            for (var n = 1; n <= attempts; n++)
            {
                var attemptAt = Min(at.AddSeconds(Math.Pow(3, n) * 10), _now);
                var success = !failed && n == attempts;
                message.DeliveryAttempts.Add(new MessageDeliveryAttempt
                {
                    MessageId = message.Id, AttemptNo = n, AttemptedAt = attemptAt,
                    Outcome = success ? DeliveryOutcome.Success : DeliveryOutcome.TransientFailure,
                    Error = success ? null : Pick(DeliveryErrors),
                    ProviderMessageId = success ? $"stub-{Guid.CreateVersion7():N}" : null,
                });
            }

            var lastAttempt = message.DeliveryAttempts[^1];
            message.AttemptCount = attempts;
            message.Status = failed ? MessageStatus.Failed : MessageStatus.Delivered;
            message.LastError = failed ? lastAttempt.Error : null;
            message.DeliveredAt = failed ? null : lastAttempt.AttemptedAt;
            claim.Messages.Add(message);
            Audit(lastAttempt.AttemptedAt, null, failed ? "RepairerMessageFailed" : "RepairerMessageDelivered", nameof(Message), message.Id.ToString(), claim,
                before: new { Status = MessageStatus.Sending }, after: new { message.Status, message.AttemptCount });
        }
        return last;
    }

    private DateTimeOffset SeedNotes(Claim claim, User adjuster, DateTimeOffset start, DateTimeOffset end)
    {
        var last = start;
        var count = _rng.Next(0, 4);
        foreach (var at in SpreadTimes(start, end, count))
        {
            var note = new ClaimNote { ClaimId = claim.Id, Body = Pick(Notes), CreatedById = adjuster.Id, CreatedAt = at };
            claim.Notes.Add(note);
            Audit(at, adjuster, "NoteAdded", nameof(ClaimNote), note.Id.ToString(), claim, after: new { note.Body });
            last = Max(last, at);
        }
        return last;
    }

    // ------------------------------------------------------------------ helpers

    private void Audit(DateTimeOffset at, User? actor, string action, string entityType, string entityId, Claim claim,
        object? before = null, object? after = null, string? reason = null)
    {
        _audit.Add(new AuditLogEntry
        {
            OccurredAt = at,
            ActorId = actor?.Id,
            ActorRole = actor?.Role.ToString() ?? "System",
            Action = action,
            EntityType = entityType,
            EntityId = entityId,
            ClaimId = claim.Id,
            CorrelationId = $"seed-{claim.ClaimNumber}",
            Reason = reason,
            Before = before is null ? null : JsonSerializer.Serialize(before, Json),
            After = after is null ? null : JsonSerializer.Serialize(after, Json),
        });
    }

    private List<DateTimeOffset> SpreadTimes(DateTimeOffset start, DateTimeOffset end, int count)
    {
        var span = Math.Max((end - start).TotalMinutes, count + 1);
        return Enumerable.Range(0, count)
            .Select(_ => _rng.NextDouble())
            .Order()
            .Select((fraction, i) => start.AddMinutes(Math.Max(1 + i, fraction * span)))
            .Select(t => Min(t, end))
            .ToList();
    }

    private static Address NewAddress(Faker f, MarketSeed market) => new()
    {
        Line1 = f.Address.StreetAddress(),
        City = f.Address.City(),
        PostalCode = f.Address.ZipCode(),
        CountryCode = market.Code,
    };

    private static Address Clone(Address a) => new()
    {
        Line1 = a.Line1, Line2 = a.Line2, City = a.City, Region = a.Region, PostalCode = a.PostalCode, CountryCode = a.CountryCode,
    };

    private bool Chance(double probability) => _rng.NextDouble() < probability;

    private T Pick<T>(IReadOnlyList<T> items) => items[_rng.Next(items.Count)];

    private T Weighted<T>(params (T Item, int Weight)[] options)
    {
        var roll = _rng.Next(options.Sum(o => o.Weight));
        foreach (var (item, weight) in options)
        {
            if (roll < weight) return item;
            roll -= weight;
        }
        return options[^1].Item;
    }

    private static decimal RoundTo(decimal value, int step) => Math.Round(value / step, MidpointRounding.AwayFromZero) * step;

    private static DateTimeOffset Min(DateTimeOffset a, DateTimeOffset b) => a < b ? a : b;

    private static DateTimeOffset Max(DateTimeOffset a, DateTimeOffset b) => a > b ? a : b;

    private static string Slug(string value)
    {
        var normalized = value.Normalize(NormalizationForm.FormD);
        var builder = new StringBuilder();
        foreach (var c in normalized)
        {
            if (char.IsAsciiLetterOrDigit(c)) builder.Append(char.ToLowerInvariant(c));
        }
        return builder.Length > 0 ? builder.ToString() : "user";
    }
}
