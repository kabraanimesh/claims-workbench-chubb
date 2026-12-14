using Claims.Api.Application.Common;
using Claims.Api.Application.Dtos.Reserves;
using Claims.Api.Application.Services.Reserves;
using Claims.Api.Domain.Events;
using Claims.Models.Entities;
using Claims.Models.Enums;
using Claims.UnitTests.Application.Fakes;

namespace Claims.UnitTests.Application;

/// <summary>Adjusters setting reserves: authority limit, ledger rows, If-Match and the rules around them.</summary>
public class ReserveChangeTests
{
    private readonly User _supervisor = TestData.Supervisor();
    private readonly User _adjuster;
    private readonly Claim _claim;
    private readonly InMemoryClaims _claims;
    private readonly FakeUnitOfWork _unitOfWork = new();
    private readonly FakeOutbox _outbox = new();

    public ReserveChangeTests()
    {
        _adjuster = TestData.Adjuster(_supervisor, limit: 25_000m);
        _claim = TestData.Claim(_adjuster); // Motor, InReview, version 3
        TestData.Reserve(_claim, _adjuster, 10_000m); // OwnDamage 10,000 approved
        _claims = new InMemoryClaims(_claim);
    }

    private ReserveService Service(User? caller = null) =>
        new(_claims, new NoQueries(), new InMemoryUsers(_supervisor, _adjuster), _unitOfWork, _outbox, FakeCaller.As(caller ?? _adjuster), new FakeClock());

    private Task<Result<ReserveChangeResultDto>> Set(decimal amount, ReserveCategory category = ReserveCategory.OwnDamage, int? version = 3) =>
        Service().RequestChangeAsync(_claim.Id, new ReserveChangeRequestDto(category, amount, " Estimate received "), version, default);

    [Fact]
    public async Task A_change_within_authority_is_approved_at_once()
    {
        var result = await Set(18_000m);

        Assert.Equal(ReserveStatus.Approved, result.Value.Status);
        var row = Assert.Single(_claims.AddedReserves);
        Assert.Equal(8_000m, row.AmountDelta);
        Assert.Equal(18_000m, row.ResultingAmount);
        Assert.Equal("Estimate received", row.Reason);
        Assert.Equal(PendingWith.Adjuster, _claim.PendingWith);
        Assert.Empty(_outbox.Events);
        Assert.Equal("ReserveSet", Assert.Single(_unitOfWork.Saves)!.Action);
        Assert.Equal("18000.00", result.Value.Claim.Financials.ApprovedReserve.Amount);
    }

    [Fact]
    public async Task A_change_above_authority_waits_for_the_supervisor()
    {
        // 10,000 approved + 20,000 more on another category = 30,000 total incurred > 25,000 limit.
        var result = await Set(20_000m, ReserveCategory.ThirdPartyProperty);

        Assert.Equal(ReserveStatus.PendingApproval, result.Value.Status);
        Assert.Equal(PendingWith.Supervisor, _claim.PendingWith);
        var requested = Assert.IsType<ReserveChangeRequested>(Assert.Single(_outbox.Events));
        Assert.Equal(20_000m, requested.ResultingAmount);
        Assert.Equal("ReserveChangeRequested", Assert.Single(_unitOfWork.Saves)!.Action);
        Assert.Equal("10000.00", result.Value.Claim.Financials.ApprovedReserve.Amount); // pending is not outstanding
    }

    [Fact]
    public async Task Reductions_never_need_approval()
    {
        TestData.Reserve(_claim, _adjuster, 20_000m, category: ReserveCategory.ThirdPartyInjury); // 30,000 total, already over

        var result = await Set(5_000m);

        Assert.Equal(ReserveStatus.Approved, result.Value.Status);
    }

    [Fact]
    public async Task It_needs_the_current_version()
    {
        Assert.Equal(ErrorType.PreconditionRequired, (await Set(12_000m, version: null)).Error!.Type);
        Assert.Equal(ErrorType.PreconditionFailed, (await Set(12_000m, version: 2)).Error!.Type);
        Assert.Empty(_claims.AddedReserves);
    }

    [Fact]
    public async Task Only_the_claims_categories_can_be_set()
    {
        var result = await Set(1_000m, ReserveCategory.PropertyDamage); // a motor claim

        Assert.Equal(ErrorType.Validation, result.Error!.Type);
        Assert.Contains("category", result.Error.Fields!.Keys);
    }

    [Fact]
    public async Task A_reserve_cannot_go_below_what_was_paid_or_stay_the_same()
    {
        _claim.Payments.Add(new Payment { ClaimId = _claim.Id, Category = ReserveCategory.OwnDamage, Amount = 4_000m, Currency = "GBP", Payee = "Garage", Reference = "P1" });

        var belowPaid = await Set(3_000m);
        var same = await Set(10_000m);

        Assert.Equal("reserve.below_paid", belowPaid.Error!.Code);
        Assert.Contains("newAmount", belowPaid.Error.Fields!.Keys);
        Assert.Equal("reserve.no_change", same.Error!.Code);
    }

    [Fact]
    public async Task One_pending_change_per_category()
    {
        await Set(40_000m);

        var second = await Set(45_000m);

        Assert.Equal(ErrorType.Conflict, second.Error!.Type);
        Assert.Equal("reserve.pending_exists", second.Error.Code);
    }

    [Fact]
    public async Task Closed_claims_and_other_peoples_claims_cannot_change()
    {
        var otherAdjuster = TestData.Adjuster(_supervisor);
        var notMine = await Service(otherAdjuster).RequestChangeAsync(_claim.Id, new ReserveChangeRequestDto(ReserveCategory.OwnDamage, 12_000m, "x"), 3, default);
        _claim.Status = ClaimStatus.Closed;
        var closed = await Set(12_000m);

        Assert.Equal(ErrorType.Forbidden, notMine.Error!.Type);
        Assert.Equal("reserve.claim_closed", closed.Error!.Code);
    }

    [Fact]
    public async Task A_reason_is_required()
    {
        var result = await Service().RequestChangeAsync(_claim.Id, new ReserveChangeRequestDto(ReserveCategory.OwnDamage, 12_000m, " "), 3, default);

        Assert.Contains("reason", result.Error!.Fields!.Keys);
    }

    [Fact]
    public async Task After_approval_a_claim_awaiting_information_goes_back_to_the_claimant()
    {
        _claim.Status = ClaimStatus.AwaitingInfo;
        await Set(40_000m);
        var pending = Assert.Single(_claims.AddedReserves);

        await new ReserveService(_claims, new NoQueries(), new InMemoryUsers(_supervisor, _adjuster), _unitOfWork, _outbox, FakeCaller.As(_supervisor), new FakeClock())
            .ApproveAsync(pending.Id, new ReserveDecisionRequestDto(null), default);

        Assert.Equal(PendingWith.Claimant, _claim.PendingWith);
    }
}
