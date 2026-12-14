using Claims.Api.Application.Common;
using Claims.Api.Application.Dtos.Partners;
using Claims.Api.Application.Interfaces;
using Claims.Api.Application.Services.Partners;
using Claims.Api.Domain.Events;
using Claims.Models.Entities;
using Claims.Models.Enums;
using Claims.UnitTests.Application.Fakes;

namespace Claims.UnitTests.Application;

public class PartnerServiceTests
{
    private readonly User _adjuster = TestData.Adjuster();
    private readonly Claim _claim;
    private readonly Repairer _motor = Repairer("Kerbside Motors", RepairerSpecialism.Motor);
    private readonly Repairer _both = Repairer("All Trades", RepairerSpecialism.Both);
    private readonly Repairer _property = Repairer("Dry Walls", RepairerSpecialism.Property);
    private readonly Repairer _abroad = Repairer("Dublin Autos", RepairerSpecialism.Motor, "IE");
    private readonly InMemoryPartners _partners;
    private readonly FakeUnitOfWork _unitOfWork = new();
    private readonly FakeOutbox _outbox = new();
    private readonly FakeClock _clock = new();

    public PartnerServiceTests()
    {
        _claim = TestData.Claim(_adjuster);
        _claim.LineOfBusiness = LineOfBusiness.Motor;
        _partners = new InMemoryPartners(_claim, _motor, _both, _property, _abroad);
    }

    private static Repairer Repairer(string name, RepairerSpecialism specialism, string market = "GB") =>
        new() { Name = name, Specialism = specialism, MarketCode = market, Email = $"{name.Replace(' ', '.')}@example.com", Rating = 4.5m };

    private RepairerService Repairers(User? caller = null) =>
        new(new InMemoryClaims(_claim), _partners, _unitOfWork, FakeCaller.As(caller ?? _adjuster), _clock);

    private MessageService Messages(User? caller = null) =>
        new(new InMemoryClaims(_claim), _partners, new NoQueries(), new InMemoryUsers(_adjuster), _unitOfWork, _outbox, FakeCaller.As(caller ?? _adjuster), _clock);

    private Task<Result<SentMessageDto>> Send(string? key = "key-1", string subject = "Estimate please", string body = "Please send your estimate.") =>
        Messages().SendAsync(_claim.Id, new SendMessageRequestDto(subject, body), key, default);

    [Fact]
    public async Task Lists_repairers_for_a_line_of_business_including_those_that_do_both()
    {
        var result = await Repairers().ListAsync(new RepairerQueryDto(RepairerSpecialism.Motor, "gb"), default);

        Assert.Equal(["Kerbside Motors", "All Trades"], result.Value.Select(r => r.Name).Order().Reverse());
    }

    [Fact]
    public async Task Assigning_replaces_the_current_repairer()
    {
        await Repairers().AssignAsync(_claim.Id, new AssignRepairerRequestDto(_motor.Id), default);
        _clock.UtcNow = _clock.UtcNow.AddHours(1);

        var result = await Repairers().AssignAsync(_claim.Id, new AssignRepairerRequestDto(_both.Id), default);

        Assert.Equal("All Trades", result.Value.Repairer.Name);
        Assert.Equal([AssignmentStatus.Cancelled, AssignmentStatus.Assigned], _partners.Assignments.Select(a => a.Status));
        var audit = _unitOfWork.Saves[^1]!;
        Assert.Equal("RepairerAssigned", audit.Action);
        Assert.Equal("All Trades", audit.Details!["RepairerName"]);
    }

    [Theory]
    [InlineData("property", "repairer.wrong_specialism")]
    [InlineData("abroad", "repairer.wrong_market")]
    public async Task Refuses_a_repairer_that_cannot_serve_the_claim(string which, string code)
    {
        var repairer = which == "property" ? _property : _abroad;

        var result = await Repairers().AssignAsync(_claim.Id, new AssignRepairerRequestDto(repairer.Id), default);

        Assert.Equal(code, result.Error!.Code);
        Assert.Empty(_partners.Assignments);
    }

    [Fact]
    public async Task Only_the_assigned_adjuster_assigns_or_messages()
    {
        var colleague = TestData.Adjuster();

        Assert.Equal(ErrorType.Forbidden, (await Repairers(colleague).AssignAsync(_claim.Id, new AssignRepairerRequestDto(_motor.Id), default)).Error!.Type);
        Assert.Equal(ErrorType.Forbidden, (await Messages(colleague).SendAsync(_claim.Id, new SendMessageRequestDto("s", "b"), "k", default)).Error!.Type);
    }

    [Fact]
    public async Task A_message_needs_a_repairer_to_go_to()
    {
        var result = await Send();

        Assert.Equal("message.no_repairer", result.Error!.Code);
    }

    [Fact]
    public async Task Sending_queues_the_message_and_an_outbox_event()
    {
        await Repairers().AssignAsync(_claim.Id, new AssignRepairerRequestDto(_motor.Id), default);

        var result = await Send();

        var message = result.Value.Message;
        Assert.Equal(MessageStatus.Queued, message.Status);
        Assert.Equal("Kerbside Motors", message.Recipient);
        var queued = Assert.IsType<MessageQueued>(Assert.Single(_outbox.Events));
        Assert.Equal(message.Id, queued.MessageId);
        Assert.Equal("RepairerMessageQueued", _unitOfWork.Saves[^1]!.Action);
    }

    [Fact]
    public async Task The_same_idempotency_key_returns_the_first_message()
    {
        await Repairers().AssignAsync(_claim.Id, new AssignRepairerRequestDto(_motor.Id), default);

        var first = await Send();
        var again = await Send(body: "Different text");

        Assert.True(again.Value.Replayed);
        Assert.Equal(first.Value.Message.Id, again.Value.Message.Id);
        Assert.Single(_partners.Messages);
        Assert.Single(_outbox.Events);
    }

    [Fact]
    public async Task Sending_requires_a_key_and_text()
    {
        await Repairers().AssignAsync(_claim.Id, new AssignRepairerRequestDto(_motor.Id), default);

        Assert.Equal("message.idempotency_key", (await Send(key: null)).Error!.Code);
        Assert.Contains("body", (await Send(body: "  ")).Error!.Fields!.Keys);
    }

    [Fact]
    public async Task Only_failed_messages_can_be_retried_and_retrying_starts_a_new_round()
    {
        await Repairers().AssignAsync(_claim.Id, new AssignRepairerRequestDto(_motor.Id), default);
        var sent = (await Send()).Value.Message;

        Assert.Equal("message.not_failed", (await Messages().RetryAsync(sent.Id, default)).Error!.Code);

        var stored = _partners.Messages.Single();
        stored.Status = MessageStatus.Failed;
        stored.AttemptCount = 5;
        var retried = await Messages().RetryAsync(sent.Id, default);

        Assert.Equal(MessageStatus.Queued, retried.Value.Status);
        Assert.Equal(0, stored.AttemptCount);
        Assert.Equal(2, _outbox.Events.OfType<MessageQueued>().Count());
        Assert.Equal("Alex Adjuster", retried.Value.CreatedBy!.DisplayName);
    }
}
