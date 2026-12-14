using Claims.Api.Application.Common;
using Claims.Api.Application.Dtos.Claims;
using Claims.Api.Application.Interfaces;
using Claims.Api.Application.Services.Claims;
using Claims.UnitTests.Application.Fakes;
using Claims.Api.Domain.Events;
using Claims.Api.Domain.Rules;
using Claims.Models.Entities;
using Claims.Models.Enums;

namespace Claims.UnitTests.Application;

public class ClaimServiceTests
{
    private readonly User _supervisor = TestData.Supervisor();
    private readonly User _adjuster;
    private readonly FakeClock _clock = new();
    private readonly FakeUnitOfWork _unitOfWork = new();
    private readonly FakeOutbox _outbox = new();

    public ClaimServiceTests() => _adjuster = TestData.Adjuster(_supervisor);

    private ClaimService Service(FakeCaller caller, params Claim[] claims) =>
        new(new InMemoryClaims(claims), new NotUsedQueries(), _unitOfWork, _outbox, caller, _clock);

    [Fact]
    public async Task Transition_without_if_match_is_rejected_as_428()
    {
        var claim = TestData.Claim(_adjuster, ClaimStatus.Registered);

        var result = await Service(FakeCaller.As(_adjuster), claim).TransitionAsync(claim.Id, new(ClaimStatus.InReview, null), null, default);

        Assert.Equal(ErrorType.PreconditionRequired, result.Error!.Type);
        Assert.Empty(_unitOfWork.Saves);
    }

    [Fact]
    public async Task Transition_with_a_stale_version_is_rejected_as_412()
    {
        var claim = TestData.Claim(_adjuster, ClaimStatus.Registered, version: 4);

        var result = await Service(FakeCaller.As(_adjuster), claim).TransitionAsync(claim.Id, new(ClaimStatus.InReview, null), 3, default);

        Assert.Equal(ErrorType.PreconditionFailed, result.Error!.Type);
        Assert.Equal(ClaimStatus.Registered, claim.Status);
    }

    [Fact]
    public async Task Another_adjuster_in_the_same_market_can_read_but_not_change_the_claim()
    {
        var colleague = TestData.Adjuster(_supervisor);
        var claim = TestData.Claim(_adjuster, ClaimStatus.Registered);
        var service = Service(FakeCaller.As(colleague), claim);

        var detail = await service.GetAsync(claim.Id, default);
        var transition = await service.TransitionAsync(claim.Id, new(ClaimStatus.InReview, null), claim.Version, default);

        Assert.True(detail.IsSuccess);
        Assert.False(detail.Value.CanEdit);
        Assert.All(detail.Value.AllowedTransitions, t => Assert.False(t.IsAllowed));
        Assert.Equal(ErrorType.Forbidden, transition.Error!.Type);
    }

    [Fact]
    public async Task A_claim_in_another_market_is_not_found()
    {
        var french = TestData.Adjuster(market: "FR");
        var claim = TestData.Claim(_adjuster);

        var result = await Service(FakeCaller.As(french), claim).GetAsync(claim.Id, default);

        Assert.Equal(ErrorType.NotFound, result.Error!.Type);
    }

    [Fact]
    public async Task Supervisors_see_their_teams_claims_only()
    {
        var otherSupervisor = TestData.Supervisor();
        var claim = TestData.Claim(_adjuster);

        Assert.True((await Service(FakeCaller.As(_supervisor), claim).GetAsync(claim.Id, default)).IsSuccess);
        Assert.Equal(ErrorType.NotFound, (await Service(FakeCaller.As(otherSupervisor), claim).GetAsync(claim.Id, default)).Error!.Type);
    }

    [Fact]
    public async Task A_missing_reason_is_a_validation_error_on_the_reason_field()
    {
        var claim = TestData.Claim(_adjuster);

        var result = await Service(FakeCaller.As(_adjuster), claim).TransitionAsync(claim.Id, new(ClaimStatus.Declined, "  "), claim.Version, default);

        Assert.Equal(ErrorType.Validation, result.Error!.Type);
        Assert.True(result.Error.Fields!.ContainsKey("reason"));
    }

    [Fact]
    public async Task A_guarded_transition_is_a_conflict()
    {
        var claim = TestData.Claim(_adjuster); // no reserve yet

        var result = await Service(FakeCaller.As(_adjuster), claim).TransitionAsync(claim.Id, new(ClaimStatus.Approved, null), claim.Version, default);

        Assert.Equal(ErrorType.Conflict, result.Error!.Type);
        Assert.Equal("claim.approve.no_reserve", result.Error.Code);
    }

    [Fact]
    public async Task A_successful_transition_updates_the_claim_restarts_the_sla_and_records_event_and_audit()
    {
        var claim = TestData.Claim(_adjuster);

        var result = await Service(FakeCaller.As(_adjuster), claim)
            .TransitionAsync(claim.Id, new(ClaimStatus.AwaitingInfo, " Need photos "), claim.Version, default);

        Assert.True(result.IsSuccess);
        Assert.Equal(ClaimStatus.AwaitingInfo, claim.Status);
        Assert.Equal(PendingWith.Claimant, claim.PendingWith);
        Assert.Equal(SlaPolicy.DueAt(claim.Priority, _clock.UtcNow), claim.SlaDueAt);
        var audit = Assert.Single(_unitOfWork.Saves);
        Assert.Equal(new AuditInfo("ClaimStatusChanged", "Need photos"), audit);
        var evt = Assert.IsType<ClaimStatusChanged>(Assert.Single(_outbox.Events));
        Assert.Equal((ClaimStatus.InReview, ClaimStatus.AwaitingInfo), (evt.From, evt.To));
    }

    [Fact]
    public async Task Closing_stamps_closed_at_and_reopening_clears_it()
    {
        var claim = TestData.Claim(_adjuster, ClaimStatus.Declined);
        var service = Service(FakeCaller.As(_adjuster), claim);

        await service.TransitionAsync(claim.Id, new(ClaimStatus.Closed, null), claim.Version, default);
        Assert.Equal(_clock.UtcNow, claim.ClosedAt);

        await service.TransitionAsync(claim.Id, new(ClaimStatus.InReview, "New evidence"), claim.Version, default);
        Assert.Null(claim.ClosedAt);
    }

    [Fact]
    public async Task A_concurrent_save_is_reported_as_stale()
    {
        var claim = TestData.Claim(_adjuster, ClaimStatus.Registered);
        _unitOfWork.FailWithConcurrencyConflict = true;

        var result = await Service(FakeCaller.As(_adjuster), claim).TransitionAsync(claim.Id, new(ClaimStatus.InReview, null), claim.Version, default);

        Assert.Equal(ErrorType.PreconditionFailed, result.Error!.Type);
    }

    [Fact]
    public async Task Detail_explains_why_approval_is_blocked_while_a_reserve_awaits_the_supervisor()
    {
        var claim = TestData.Claim(_adjuster, pendingWith: PendingWith.Supervisor);
        TestData.Reserve(claim, _adjuster, 5_000m);
        TestData.Reserve(claim, _adjuster, 30_000m, ReserveStatus.PendingApproval);

        var detail = (await Service(FakeCaller.As(_adjuster), claim).GetAsync(claim.Id, default)).Value;

        Assert.True(detail.Financials.HasPendingReserve);
        Assert.Equal("5000.00", detail.Financials.Outstanding.Amount);
        Assert.Equal("30000.00", detail.Financials.PendingReserve.Amount);
        Assert.All(detail.AllowedTransitions, t => Assert.False(t.IsAllowed));
    }

    [Fact]
    public async Task Notes_are_validated_trimmed_and_audited()
    {
        var claim = TestData.Claim(_adjuster);
        var claims = new InMemoryClaims(claim);
        var service = new ClaimService(claims, new NotUsedQueries(), _unitOfWork, _outbox, FakeCaller.As(_adjuster), _clock);

        var empty = await service.AddNoteAsync(claim.Id, new AddNoteRequestDto(" "), default);
        var added = await service.AddNoteAsync(claim.Id, new AddNoteRequestDto("  Called the policyholder. "), default);

        Assert.Equal(ErrorType.Validation, empty.Error!.Type);
        Assert.Equal("Called the policyholder.", added.Value.Body);
        Assert.Equal(_adjuster.DisplayName, added.Value.CreatedBy.DisplayName);
        Assert.Equal("Called the policyholder.", Assert.Single(claims.AddedNotes).Body);
        Assert.Equal("NoteAdded", Assert.Single(_unitOfWork.Saves)!.Action);
    }

    private sealed class NotUsedQueries : IClaimQueries
    {
        public Task<CaseloadResult> GetCaseloadAsync(CaseloadCriteria criteria, CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        public Task<IReadOnlyList<NoteRow>> GetNotesAsync(Guid claimId, int take, CancellationToken cancellationToken) =>
            throw new NotSupportedException();
    }
}
