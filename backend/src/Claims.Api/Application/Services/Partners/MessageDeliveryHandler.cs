using System.Text.Json;
using Claims.Api.Application.Common;
using Claims.Api.Application.Interfaces;
using Claims.Api.Domain.Events;
using Claims.Api.Domain.Rules;
using Claims.Models.Entities;
using Claims.Models.Enums;

namespace Claims.Api.Application.Services.Partners;

/// <summary>Worker settings for message delivery.</summary>
public sealed class DeliveryOptions
{
    public const string SectionName = "Delivery";

    /// <summary>First retry delay; later ones are multiples of it (see <see cref="DeliveryPolicy"/>).</summary>
    public TimeSpan RetryBaseDelay { get; set; } = TimeSpan.FromSeconds(10);
}

/// <summary>
/// Delivers a queued message (worker side of ADR 0006). One attempt per run: success → Delivered; a transient failure
/// → Sending with the attempt recorded and the outbox row rescheduled after a backoff; a permanent failure or the
/// fifth failure → Failed plus a <see cref="MessageFailed"/> event. Seeing the event again after the message is
/// settled does nothing, so at-least-once dispatch is safe.
/// </summary>
internal sealed class MessageDeliveryHandler(
    IPartnerRepository partners,
    INotificationChannel channel,
    IUnitOfWork unitOfWork,
    IOutbox outbox,
    IClock clock,
    DeliveryOptions options,
    Func<double> random) : IOutboxHandler
{
    public string EventType => nameof(MessageQueued);

    public async Task<OutboxOutcome> HandleAsync(string payload, CancellationToken cancellationToken)
    {
        var queued = JsonSerializer.Deserialize<MessageQueued>(payload, OutboxJson.Options)
            ?? throw new InvalidOperationException("Empty MessageQueued payload.");
        var message = await partners.GetMessageAsync(queued.MessageId, cancellationToken).ConfigureAwait(false);
        if (message is null || message.Status is MessageStatus.Delivered or MessageStatus.Failed) return OutboxOutcome.Done;

        var repairer = message.Assignment?.Repairer;
        var result = repairer is null
            ? DeliveryResult.Failure("The message has no repairer to send to.", permanent: true)
            : await channel.SendAsync(new OutboundEmail(message.Id, repairer.Email, message.Subject, message.Body), cancellationToken).ConfigureAwait(false);

        var now = clock.UtcNow;
        message.AttemptCount++;
        var attemptNo = message.DeliveryAttempts.Select(a => a.AttemptNo).DefaultIfEmpty(0).Max() + 1;
        var attempt = new MessageDeliveryAttempt
        {
            MessageId = message.Id,
            AttemptNo = attemptNo,
            AttemptedAt = now,
            Outcome = result.Delivered ? DeliveryOutcome.Success : result.Permanent ? DeliveryOutcome.PermanentFailure : DeliveryOutcome.TransientFailure,
            Error = Truncate(result.Error),
            ProviderMessageId = result.ProviderMessageId,
        };
        partners.AddAttempt(attempt);

        if (result.Delivered)
        {
            message.Status = MessageStatus.Delivered;
            message.DeliveredAt = now;
            message.LastError = null;
            await unitOfWork.SaveChangesAsync(new AuditInfo("RepairerMessageDelivered"), cancellationToken).ConfigureAwait(false);
            return OutboxOutcome.Done;
        }

        message.LastError = attempt.Error;
        if (!result.Permanent && DeliveryPolicy.CanRetry(message.AttemptCount))
        {
            message.Status = MessageStatus.Sending;
            await unitOfWork.SaveChangesAsync(new AuditInfo("RepairerMessageAttemptFailed"), cancellationToken).ConfigureAwait(false);
            return OutboxOutcome.Retry(now + DeliveryPolicy.DelayAfter(message.AttemptCount, options.RetryBaseDelay, random()));
        }

        message.Status = MessageStatus.Failed;
        outbox.Enqueue(new MessageFailed(message.Id, message.ClaimId, message.CreatedById, message.LastError));
        await unitOfWork.SaveChangesAsync(new AuditInfo("RepairerMessageFailed"), cancellationToken).ConfigureAwait(false);
        return OutboxOutcome.Done;
    }

    private static string? Truncate(string? error) => error is { Length: > 2000 } ? error[..2000] : error;
}
