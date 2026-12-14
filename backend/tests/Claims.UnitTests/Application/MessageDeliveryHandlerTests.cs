using System.Text.Json;
using Claims.Api.Application.Common;
using Claims.Api.Application.Interfaces;
using Claims.Api.Application.Services.Partners;
using Claims.Api.Domain.Events;
using Claims.Models.Entities;
using Claims.Models.Enums;
using Claims.UnitTests.Application.Fakes;

namespace Claims.UnitTests.Application;

public class MessageDeliveryHandlerTests
{
    private readonly Claim _claim = TestData.Claim(TestData.Adjuster());
    private readonly InMemoryPartners _partners;
    private readonly FakeChannel _channel = new();
    private readonly FakeUnitOfWork _unitOfWork = new();
    private readonly FakeOutbox _outbox = new();
    private readonly FakeClock _clock = new();
    private readonly Message _message;

    public MessageDeliveryHandlerTests()
    {
        var repairer = new Repairer { Name = "Kerbside Motors", MarketCode = "GB", Email = "kerbside@example.com", Specialism = RepairerSpecialism.Motor };
        _partners = new InMemoryPartners(_claim, repairer);
        var assignment = new RepairAssignment { ClaimId = _claim.Id, RepairerId = repairer.Id, Repairer = repairer, Currency = "GBP" };
        _partners.AddAssignment(assignment);
        _message = new Message { ClaimId = _claim.Id, AssignmentId = assignment.Id, Assignment = assignment, Subject = "Estimate", Body = "Please." };
        _partners.AddMessage(_message);
    }

    private Task<OutboxOutcome> Run() =>
        new MessageDeliveryHandler(_partners, _channel, _unitOfWork, _outbox, _clock,
                new DeliveryOptions { RetryBaseDelay = TimeSpan.FromSeconds(10) }, () => 0.5)
            .HandleAsync(JsonSerializer.Serialize(new MessageQueued(_message.Id, _claim.Id), OutboxJson.Options), default);

    [Fact]
    public async Task Delivers_and_records_the_attempt()
    {
        var outcome = await Run();

        Assert.Equal(OutboxOutcome.Done, outcome);
        Assert.Equal("kerbside@example.com", Assert.Single(_channel.Sent).To);
        Assert.Equal(MessageStatus.Delivered, _message.Status);
        Assert.Equal(_clock.UtcNow, _message.DeliveredAt);
        var attempt = Assert.Single(_message.DeliveryAttempts);
        Assert.Equal((1, DeliveryOutcome.Success, "provider-1"), (attempt.AttemptNo, attempt.Outcome, attempt.ProviderMessageId));
        Assert.Equal("RepairerMessageDelivered", Assert.Single(_unitOfWork.Saves)!.Action);
    }

    [Fact]
    public async Task A_transient_failure_is_retried_after_a_backoff()
    {
        _channel.Results.Enqueue(DeliveryResult.Failure("timeout"));

        var outcome = await Run();

        Assert.Equal(_clock.UtcNow.AddSeconds(10), outcome.RetryAt);
        Assert.Equal(MessageStatus.Sending, _message.Status);
        Assert.Equal((1, "timeout"), (_message.AttemptCount, _message.LastError));
        Assert.Equal(DeliveryOutcome.TransientFailure, Assert.Single(_message.DeliveryAttempts).Outcome);
        Assert.Empty(_outbox.Events);
    }

    [Fact]
    public async Task Fails_after_five_attempts_and_says_so()
    {
        for (var i = 0; i < 5; i++) _channel.Results.Enqueue(DeliveryResult.Failure($"timeout {i + 1}"));

        var outcomes = new List<OutboxOutcome>();
        for (var i = 0; i < 5; i++) outcomes.Add(await Run());

        Assert.Equal([10, 30, 120, 600], outcomes.Take(4).Select(o => (o.RetryAt!.Value - _clock.UtcNow).TotalSeconds));
        Assert.Equal(OutboxOutcome.Done, outcomes[^1]);
        Assert.Equal(MessageStatus.Failed, _message.Status);
        Assert.Equal([1, 2, 3, 4, 5], _message.DeliveryAttempts.Select(a => a.AttemptNo));
        var failed = Assert.IsType<MessageFailed>(Assert.Single(_outbox.Events));
        Assert.Equal("timeout 5", failed.LastError);
        Assert.Equal("RepairerMessageFailed", _unitOfWork.Saves[^1]!.Action);
    }

    [Fact]
    public async Task A_permanent_failure_is_not_retried()
    {
        _channel.Results.Enqueue(DeliveryResult.Failure("mailbox does not exist", permanent: true));

        var outcome = await Run();

        Assert.Equal(OutboxOutcome.Done, outcome);
        Assert.Equal(MessageStatus.Failed, _message.Status);
        Assert.Equal(DeliveryOutcome.PermanentFailure, Assert.Single(_message.DeliveryAttempts).Outcome);
    }

    [Fact]
    public async Task Seeing_the_event_again_after_delivery_sends_nothing()
    {
        await Run();
        await Run();

        Assert.Single(_channel.Sent);
        Assert.Single(_message.DeliveryAttempts);
    }

    [Fact]
    public async Task Attempt_numbers_carry_on_after_a_manual_retry()
    {
        _message.DeliveryAttempts.AddRange(Enumerable.Range(1, 5).Select(n => new MessageDeliveryAttempt { MessageId = _message.Id, AttemptNo = n }));
        _message.Status = MessageStatus.Queued; // what RetryAsync leaves

        await Run();

        Assert.Equal(6, _message.DeliveryAttempts[^1].AttemptNo);
        Assert.Equal(1, _message.AttemptCount);
    }
}
