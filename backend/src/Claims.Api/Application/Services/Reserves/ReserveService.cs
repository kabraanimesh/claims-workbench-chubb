using Claims.Api.Application.Common;
using Claims.Api.Application.Dtos.Reserves;
using Claims.Api.Application.Interfaces;
using Claims.Api.Application.Validators;
using Claims.Api.Domain.Events;
using Claims.Api.Domain.Rules;
using Claims.Models.Enums;

namespace Claims.Api.Application.Services.Reserves;

public interface IReserveService
{
    Task<Result<ReserveDecisionDto>> ApproveAsync(Guid reserveTransactionId, ReserveDecisionRequestDto request, CancellationToken cancellationToken);

    Task<Result<ReserveDecisionDto>> RejectAsync(Guid reserveTransactionId, ReserveDecisionRequestDto request, CancellationToken cancellationToken);
}

/// <summary>
/// Supervisor decisions on reserve changes above an adjuster's authority (ADR 0011). Only the adjuster's own
/// supervisor may decide, and only within the supervisor's own authority.
/// </summary>
internal sealed class ReserveService(
    IClaimRepository claims,
    IUserRepository users,
    IUnitOfWork unitOfWork,
    IOutbox outbox,
    IRequestContext caller,
    IClock clock) : IReserveService
{
    public Task<Result<ReserveDecisionDto>> ApproveAsync(Guid reserveTransactionId, ReserveDecisionRequestDto request, CancellationToken cancellationToken) =>
        DecideAsync(reserveTransactionId, request, approve: true, cancellationToken);

    public Task<Result<ReserveDecisionDto>> RejectAsync(Guid reserveTransactionId, ReserveDecisionRequestDto request, CancellationToken cancellationToken) =>
        DecideAsync(reserveTransactionId, request, approve: false, cancellationToken);

    private async Task<Result<ReserveDecisionDto>> DecideAsync(Guid id, ReserveDecisionRequestDto request, bool approve, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (caller.UserId is not { } supervisorId || caller.Role != UserRole.Supervisor)
        {
            return Error.Forbidden("Only supervisors can decide reserve changes.");
        }
        if (RequestValidators.Validate(request, noteRequired: !approve) is { } invalid) return invalid;

        var claimId = await claims.FindClaimIdForReserveAsync(id, ct).ConfigureAwait(false);
        var claim = claimId is { } cid ? await claims.GetForUpdateAsync(cid, ct).ConfigureAwait(false) : null;
        if (claim is null || claim.AssignedAdjuster?.SupervisorId != supervisorId) return Error.NotFound("Reserve change", id);

        var reserve = claim.ReserveTransactions.Single(r => r.Id == id);
        if (reserve.Status != ReserveStatus.PendingApproval)
        {
            return Error.Conflict("reserve.already_decided", $"This reserve change was already {reserve.Status.ToString().ToLowerInvariant()}.");
        }

        if (approve)
        {
            var supervisor = await users.GetByIdAsync(supervisorId, ct).ConfigureAwait(false);
            var resultingIncurred = FinancialCalculator.Calculate(claim.ReserveTransactions, claim.Payments).ApprovedReserveTotal + reserve.AmountDelta;
            if (supervisor is null || resultingIncurred > supervisor.ReserveAuthorityLimit)
            {
                return Error.Forbidden("This change exceeds your own reserve authority and needs escalation.");
            }
        }

        var note = string.IsNullOrWhiteSpace(request.Note) ? null : request.Note.Trim();
        reserve.Status = approve ? ReserveStatus.Approved : ReserveStatus.Rejected;
        reserve.DecidedById = supervisorId;
        reserve.DecidedAt = clock.UtcNow;
        reserve.DecisionNote = note;

        // Hand the claim back to the adjuster once nothing else awaits the supervisor.
        if (claim.PendingWith == PendingWith.Supervisor && !claim.ReserveTransactions.Any(r => r.Status == ReserveStatus.PendingApproval))
        {
            claim.PendingWith = PendingWith.Adjuster;
        }

        outbox.Enqueue(new ReserveDecided(reserve.Id, claim.Id, claim.AssignedAdjusterId, approve, note));

        try
        {
            await unitOfWork.SaveChangesAsync(new AuditInfo(approve ? "ReserveApproved" : "ReserveRejected", note), ct).ConfigureAwait(false);
        }
        catch (ConcurrencyConflictException)
        {
            return Error.StaleVersion();
        }

        return new ReserveDecisionDto(reserve.Id, claim.Id, reserve.Status, reserve.DecidedAt.Value, note, claim.PendingWith);
    }
}
