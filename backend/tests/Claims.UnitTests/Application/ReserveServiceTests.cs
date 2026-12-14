using Claims.Api.Application.Common;
using Claims.Api.Application.Dtos.Reserves;
using Claims.Api.Application.Services.Reserves;
using Claims.UnitTests.Application.Fakes;
using Claims.Api.Domain.Events;
using Claims.Models.Entities;
using Claims.Models.Enums;

namespace Claims.UnitTests.Application;

public class ReserveServiceTests
{
    private readonly User _supervisor = TestData.Supervisor(limit: 100_000m);
    private readonly User _adjuster;
    private readonly Claim _claim;
    private readonly ReserveTransaction _pending;
    private readonly FakeUnitOfWork _unitOfWork = new();
    private readonly FakeOutbox _outbox = new();

    public ReserveServiceTests()
    {
        _adjuster = TestData.Adjuster(_supervisor);
        _claim = TestData.Claim(_adjuster, pendingWith: PendingWith.Supervisor);
        TestData.Reserve(_claim, _adjuster, 10_000m);
        _pending = TestData.Reserve(_claim, _adjuster, 30_000m, ReserveStatus.PendingApproval);
    }

    private ReserveService Service(User caller) =>
        new(new InMemoryClaims(_claim), new NoQueries(), new InMemoryUsers(_supervisor, _adjuster), _unitOfWork, _outbox, FakeCaller.As(caller), new FakeClock());

    [Fact]
    public async Task Approving_hands_the_claim_back_to_the_adjuster()
    {
        var result = await Service(_supervisor).ApproveAsync(_pending.Id, new ReserveDecisionRequestDto("Estimate checked"), default);

        Assert.True(result.IsSuccess);
        Assert.Equal(ReserveStatus.Approved, _pending.Status);
        Assert.Equal(_supervisor.Id, _pending.DecidedById);
        Assert.Equal(PendingWith.Adjuster, _claim.PendingWith);
        Assert.True(Assert.IsType<ReserveDecided>(Assert.Single(_outbox.Events)).Approved);
        Assert.Equal("ReserveApproved", Assert.Single(_unitOfWork.Saves)!.Action);
    }

    [Fact]
    public async Task Rejecting_needs_a_note()
    {
        var withoutNote = await Service(_supervisor).RejectAsync(_pending.Id, new ReserveDecisionRequestDto(null), default);
        var withNote = await Service(_supervisor).RejectAsync(_pending.Id, new ReserveDecisionRequestDto("Get a second estimate"), default);

        Assert.Equal(ErrorType.Validation, withoutNote.Error!.Type);
        Assert.Equal(ReserveStatus.Rejected, withNote.Value.Status);
        Assert.Equal(PendingWith.Adjuster, _claim.PendingWith);
    }

    [Fact]
    public async Task Adjusters_cannot_decide()
    {
        var result = await Service(_adjuster).ApproveAsync(_pending.Id, new ReserveDecisionRequestDto(null), default);

        Assert.Equal(ErrorType.Forbidden, result.Error!.Type);
    }

    [Fact]
    public async Task Another_teams_supervisor_does_not_see_the_request()
    {
        var other = TestData.Supervisor();
        var service = new ReserveService(new InMemoryClaims(_claim), new NoQueries(), new InMemoryUsers(other), _unitOfWork, _outbox, FakeCaller.As(other), new FakeClock());

        var result = await service.ApproveAsync(_pending.Id, new ReserveDecisionRequestDto(null), default);

        Assert.Equal(ErrorType.NotFound, result.Error!.Type);
    }

    [Fact]
    public async Task A_decided_change_cannot_be_decided_again()
    {
        await Service(_supervisor).ApproveAsync(_pending.Id, new ReserveDecisionRequestDto(null), default);

        var again = await Service(_supervisor).RejectAsync(_pending.Id, new ReserveDecisionRequestDto("Changed my mind"), default);

        Assert.Equal(ErrorType.Conflict, again.Error!.Type);
    }

    [Fact]
    public async Task Supervisors_cannot_approve_beyond_their_own_authority()
    {
        var big = TestData.Reserve(_claim, _adjuster, 95_000m, ReserveStatus.PendingApproval, ReserveCategory.ThirdPartyInjury);

        var result = await Service(_supervisor).ApproveAsync(big.Id, new ReserveDecisionRequestDto(null), default);

        Assert.Equal(ErrorType.Forbidden, result.Error!.Type);
        Assert.Equal(ReserveStatus.PendingApproval, big.Status);
    }

    [Fact]
    public async Task The_claim_stays_with_the_supervisor_while_another_change_is_pending()
    {
        TestData.Reserve(_claim, _adjuster, 1_000m, ReserveStatus.PendingApproval, ReserveCategory.Expenses);

        await Service(_supervisor).ApproveAsync(_pending.Id, new ReserveDecisionRequestDto(null), default);

        Assert.Equal(PendingWith.Supervisor, _claim.PendingWith);
    }
}
