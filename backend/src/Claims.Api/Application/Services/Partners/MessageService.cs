using Claims.Api.Application.Common;
using Claims.Api.Application.Dtos.Partners;
using Claims.Api.Application.Interfaces;
using Claims.Api.Application.Mapping;
using Claims.Api.Application.Security;
using Claims.Api.Application.Validators;
using Claims.Api.Domain.Events;
using Claims.Api.Domain.Rules;
using Claims.Models.Entities;
using Claims.Models.Enums;

namespace Claims.Api.Application.Services.Partners;

public interface IMessageService
{
    Task<Result<IReadOnlyList<MessageDto>>> GetThreadAsync(Guid claimId, CancellationToken cancellationToken);

    /// <summary>Queues a message to the claim's repairer; the worker delivers it. A repeated key returns the first message.</summary>
    Task<Result<SentMessageDto>> SendAsync(Guid claimId, SendMessageRequestDto request, string? idempotencyKey, CancellationToken cancellationToken);

    /// <summary>Queues a failed message again with a fresh set of attempts.</summary>
    Task<Result<MessageDto>> RetryAsync(Guid messageId, CancellationToken cancellationToken);
}

/// <summary>
/// Messages to partner repairers (ADR 0006). Sending only writes the message and a <see cref="MessageQueued"/> outbox
/// event in one transaction and answers 202; the worker delivers it, so a slow or failing provider never blocks the adjuster.
/// </summary>
internal sealed class MessageService(
    IClaimRepository claims,
    IPartnerRepository partners,
    IClaimQueries queries,
    IUserRepository users,
    IUnitOfWork unitOfWork,
    IOutbox outbox,
    IRequestContext caller,
    IClock clock) : IMessageService
{
    public const int MaxMessages = 500;
    public const int MaxIdempotencyKeyLength = 100;

    public async Task<Result<IReadOnlyList<MessageDto>>> GetThreadAsync(Guid claimId, CancellationToken cancellationToken)
    {
        if (caller.UserId is null) return Error.Unauthorized("Sign in required.");
        var access = await claims.GetAccessInfoAsync(claimId, cancellationToken).ConfigureAwait(false);
        if (access is null || !ClaimAccess.CanRead(caller, access)) return Error.NotFound("Claim", claimId);

        var canWork = ClaimAccess.CanWork(caller, access.AssignedAdjusterId);
        var rows = await queries.GetMessagesAsync(claimId, MaxMessages, cancellationToken).ConfigureAwait(false);
        return rows.Select(r => PartnerMapping.ToDto(r, canWork)).ToList();
    }

    public async Task<Result<SentMessageDto>> SendAsync(Guid claimId, SendMessageRequestDto request, string? idempotencyKey, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (caller.UserId is not { } userId) return Error.Unauthorized("Sign in required.");

        var access = await claims.GetAccessInfoAsync(claimId, cancellationToken).ConfigureAwait(false);
        if (access is null || !ClaimAccess.CanRead(caller, access)) return Error.NotFound("Claim", claimId);
        if (!ClaimAccess.CanWork(caller, access.AssignedAdjusterId)) return Error.Forbidden(ClaimMapping.NotAssignedReason);

        var key = idempotencyKey?.Trim();
        if (string.IsNullOrEmpty(key) || key.Length > MaxIdempotencyKeyLength)
        {
            return Error.Validation("message.idempotency_key",
                $"Send an Idempotency-Key header (1–{MaxIdempotencyKeyLength} characters) so a retried send isn't delivered twice.",
                new Dictionary<string, string[]> { ["Idempotency-Key"] = ["Required."] });
        }
        // Namespaced by user, as for document uploads: keys can't collide across people or reveal their messages.
        var scopedKey = $"{userId:N}:{key}";
        if (await partners.FindMessageByIdempotencyKeyAsync(scopedKey, cancellationToken).ConfigureAwait(false) is { } earlier)
        {
            return earlier.ClaimId == claimId
                ? new SentMessageDto(PartnerMapping.ToDto(earlier, caller.DisplayName, earlier.Assignment?.Repairer?.Name, callerCanWork: true), Replayed: true)
                : Error.Conflict("message.idempotency_key_reused", "This Idempotency-Key was already used for a message on another claim.");
        }

        if (RequestValidators.Validate(request) is { } invalid) return invalid;

        var claim = await partners.GetClaimInfoAsync(claimId, cancellationToken).ConfigureAwait(false) ?? throw new InvalidOperationException("Claim vanished.");
        if (RepairerRules.CheckClaimOpen(claim.Status) is { } closed) return Error.FromDomain(closed);
        var assignment = await partners.GetCurrentAssignmentAsync(claimId, cancellationToken).ConfigureAwait(false);
        if (assignment?.Repairer is not { } repairer)
        {
            return Error.Conflict("message.no_repairer", "Assign a repairer before sending a message.");
        }

        var message = new Message
        {
            ClaimId = claimId,
            AssignmentId = assignment.Id,
            Direction = MessageDirection.Outbound,
            Channel = MessageChannel.Email,
            Subject = request.Subject.Trim(),
            Body = request.Body.Trim(),
            Status = MessageStatus.Queued,
            CreatedById = userId,
            CreatedAt = clock.UtcNow,
            IdempotencyKey = scopedKey,
        };
        partners.AddMessage(message);
        outbox.Enqueue(new MessageQueued(message.Id, claimId));
        await unitOfWork.SaveChangesAsync(
            new AuditInfo("RepairerMessageQueued", Details: new Dictionary<string, object?> { ["RepairerName"] = repairer.Name }),
            cancellationToken).ConfigureAwait(false);

        return new SentMessageDto(PartnerMapping.ToDto(message, caller.DisplayName, repairer.Name, callerCanWork: true), Replayed: false);
    }

    public async Task<Result<MessageDto>> RetryAsync(Guid messageId, CancellationToken cancellationToken)
    {
        if (caller.UserId is null) return Error.Unauthorized("Sign in required.");
        var message = await partners.GetMessageAsync(messageId, cancellationToken).ConfigureAwait(false);
        var access = message is null ? null : await claims.GetAccessInfoAsync(message.ClaimId, cancellationToken).ConfigureAwait(false);
        if (message is null || access is null || !ClaimAccess.CanRead(caller, access)) return Error.NotFound("Message", messageId);
        if (!ClaimAccess.CanWork(caller, access.AssignedAdjusterId)) return Error.Forbidden(ClaimMapping.NotAssignedReason);
        if (!PartnerMapping.CanRetry(message))
        {
            return Error.Conflict("message.not_failed", $"Only failed messages can be retried; this one is {message.Status.ToString().ToLowerInvariant()}.");
        }

        // A fresh round of attempts; earlier attempts stay in the history (numbering carries on).
        message.Status = MessageStatus.Queued;
        message.AttemptCount = 0;
        outbox.Enqueue(new MessageQueued(message.Id, message.ClaimId));
        await unitOfWork.SaveChangesAsync(new AuditInfo("RepairerMessageRetried"), cancellationToken).ConfigureAwait(false);

        var creator = message.CreatedById is { } by ? await users.GetByIdAsync(by, cancellationToken).ConfigureAwait(false) : null;
        return PartnerMapping.ToDto(message, creator?.DisplayName, message.Assignment?.Repairer?.Name, callerCanWork: true);
    }
}
