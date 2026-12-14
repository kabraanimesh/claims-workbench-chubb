using Claims.Api.Application.Common;
using Claims.Api.Application.Dtos.Reserves;
using Claims.Api.Application.Interfaces;
using Claims.Api.Application.Mapping;
using Claims.Api.Application.Security;
using Claims.Api.Application.Validators;
using Claims.Api.Domain.Events;
using Claims.Api.Domain.Rules;
using Claims.Models.Entities;
using Claims.Models.Enums;

namespace Claims.Api.Application.Services.Reserves;

public interface IReserveService
{
    Task<Result<ReserveLedgerDto>> GetLedgerAsync(Guid claimId, CancellationToken cancellationToken);

    /// <param name="expectedVersion">From <c>If-Match</c>; null when the header was missing.</param>
    Task<Result<ReserveChangeResultDto>> RequestChangeAsync(Guid claimId, ReserveChangeRequestDto request, int? expectedVersion, CancellationToken cancellationToken);

    Task<Result<ReserveDecisionDto>> ApproveAsync(Guid reserveTransactionId, ReserveDecisionRequestDto request, CancellationToken cancellationToken);

    Task<Result<ReserveDecisionDto>> RejectAsync(Guid reserveTransactionId, ReserveDecisionRequestDto request, CancellationToken cancellationToken);
}

/// <summary>
/// The reserve ledger (ADR 0011). Adjusters set a category's new total; changes that take the claim's total incurred
/// above their authority wait for their supervisor. Only the adjuster's own supervisor may decide, and only within
/// the supervisor's own authority.
/// </summary>
internal sealed class ReserveService(
    IClaimRepository claims,
    IClaimQueries queries,
    IUserRepository users,
    IUnitOfWork unitOfWork,
    IOutbox outbox,
    IRequestContext caller,
    IClock clock) : IReserveService
{
    /// <summary>Ledger rows are few per claim; this cap only guards against a runaway claim.</summary>
    public const int MaxLedgerEntries = 500;

    public async Task<Result<ReserveLedgerDto>> GetLedgerAsync(Guid claimId, CancellationToken cancellationToken)
    {
        if (caller.UserId is null) return Error.Unauthorized("Sign in required.");

        var claim = await claims.GetDetailAsync(claimId, cancellationToken).ConfigureAwait(false);
        if (claim is null || !ClaimAccess.CanRead(caller, claim.MarketCode, claim.AssignedAdjuster?.SupervisorId))
        {
            return Error.NotFound("Claim", claimId);
        }

        var works = ClaimAccess.CanWork(caller, claim.AssignedAdjusterId);
        var blocked = !works ? ClaimMapping.NotAssignedReason : ReserveRules.CheckCanChange(claim.Status)?.Message;
        var rows = await queries.GetReserveLedgerAsync(claimId, MaxLedgerEntries, cancellationToken).ConfigureAwait(false);

        return new ReserveLedgerDto(
            ReserveRules.CategoriesFor(claim.LineOfBusiness),
            blocked is null,
            blocked,
            works && claim.AssignedAdjuster is { } adjuster ? CommonMapping.Money(adjuster.ReserveAuthorityLimit, claim.Currency) : null,
            rows.Select(ReserveMapping.ToDto).ToList());
    }

    public async Task<Result<ReserveChangeResultDto>> RequestChangeAsync(
        Guid claimId, ReserveChangeRequestDto request, int? expectedVersion, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (caller.UserId is not { } userId) return Error.Unauthorized("Sign in required.");
        if (RequestValidators.Validate(request) is { } invalid) return invalid;

        var claim = await claims.GetForUpdateAsync(claimId, cancellationToken).ConfigureAwait(false);
        if (claim is null || !ClaimAccess.CanRead(caller, claim.MarketCode, claim.AssignedAdjuster?.SupervisorId))
        {
            return Error.NotFound("Claim", claimId);
        }
        if (!ClaimAccess.CanWork(caller, claim.AssignedAdjusterId) || claim.AssignedAdjuster is not { } adjuster)
        {
            return Error.Forbidden(ClaimMapping.NotAssignedReason);
        }
        if (expectedVersion is null) return Error.VersionRequired();
        if (expectedVersion != claim.Version) return Error.StaleVersion();
        if (ReserveRules.CheckCanChange(claim.Status) is { } closed) return Error.FromDomain(closed);
        if (!ReserveRules.CategoriesFor(claim.LineOfBusiness).Contains(request.Category))
        {
            return FieldError("reserve.category", "category", $"A {claim.LineOfBusiness} claim has no {request.Category} reserve.");
        }

        var financials = FinancialCalculator.Calculate(claim.ReserveTransactions, claim.Payments);
        var category = financials.For(request.Category);
        var (decision, domainError) = ReserveAuthorityPolicy.Evaluate(new ReserveChangeRequest(
            request.Category,
            category.ApprovedReserve,
            category.Paid,
            request.NewAmount,
            financials.ApprovedReserveTotal,
            adjuster.ReserveAuthorityLimit,
            claim.ReserveTransactions.Any(r => r.Category == request.Category && r.Status == ReserveStatus.PendingApproval)));
        if (domainError is not null)
        {
            return domainError.Code == "reserve.pending_exists"
                ? Error.FromDomain(domainError)
                : FieldError(domainError.Code, "newAmount", domainError.Message);
        }
        if (decision!.RequiresApproval && adjuster.SupervisorId is null)
        {
            return Error.Conflict("reserve.no_supervisor", "This change needs supervisor approval, but you have no supervisor assigned.");
        }

        var reason = request.Reason.Trim();
        var change = new ReserveTransaction
        {
            ClaimId = claim.Id,
            Category = request.Category,
            AmountDelta = decision.Delta,
            ResultingAmount = request.NewAmount,
            Currency = claim.Currency,
            Reason = reason,
            Status = decision.RequiresApproval ? ReserveStatus.PendingApproval : ReserveStatus.Approved,
            RequestedById = userId,
            RequestedAt = clock.UtcNow,
        };
        if (decision.RequiresApproval)
        {
            claim.PendingWith = PendingWith.Supervisor; // leaves the adjuster's "My actions" until decided
            outbox.Enqueue(new ReserveChangeRequested(change.Id, claim.Id, userId, change.Category, change.ResultingAmount));
        }
        claims.AddReserveChange(claim, change);

        try
        {
            var action = decision.RequiresApproval ? "ReserveChangeRequested" : "ReserveSet";
            await unitOfWork.SaveChangesAsync(new AuditInfo(action, reason), cancellationToken).ConfigureAwait(false);
        }
        catch (ConcurrencyConflictException)
        {
            return Error.StaleVersion();
        }

        var updated = await claims.GetDetailAsync(claimId, cancellationToken).ConfigureAwait(false);
        return new ReserveChangeResultDto(change.Id, change.Status, ClaimMapping.ToDetail(updated!, canEdit: true, clock.UtcNow));
    }

    private static Error FieldError(string code, string field, string message) =>
        Error.Validation(code, message, new Dictionary<string, string[]> { [field] = [message] });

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

        // Once nothing else awaits the supervisor, the claim goes back to whoever its status says acts next
        // (the claimant while information is awaited, otherwise the adjuster).
        if (claim.PendingWith == PendingWith.Supervisor && !claim.ReserveTransactions.Any(r => r.Status == ReserveStatus.PendingApproval))
        {
            claim.PendingWith = ClaimStateMachine.PendingWithAfter(claim.Status);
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
