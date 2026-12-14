using Claims.Api.Application.Common;
using Claims.Api.Application.Dtos.Claims;
using Claims.Api.Application.Interfaces;
using Claims.Api.Application.Mapping;
using Claims.Api.Application.Security;
using Claims.Api.Application.Validators;
using Claims.Api.Domain.Events;
using Claims.Api.Domain.Rules;
using Claims.Models.Entities;
using Claims.Models.Enums;

namespace Claims.Api.Application.Services.Claims;

public interface IClaimService
{
    Task<Result<CaseloadPageDto>> GetCaseloadAsync(ClaimListQueryDto query, CancellationToken cancellationToken);

    Task<Result<ClaimDetailDto>> GetAsync(Guid claimId, CancellationToken cancellationToken);

    /// <param name="expectedVersion">From <c>If-Match</c>; null when the header was missing.</param>
    Task<Result<ClaimDetailDto>> TransitionAsync(Guid claimId, TransitionRequestDto request, int? expectedVersion, CancellationToken cancellationToken);

    Task<Result<NoteDto>> AddNoteAsync(Guid claimId, AddNoteRequestDto request, CancellationToken cancellationToken);

    Task<Result<IReadOnlyList<NoteDto>>> GetNotesAsync(Guid claimId, CancellationToken cancellationToken);
}

internal sealed class ClaimService(
    IClaimRepository claims,
    IClaimQueries queries,
    IUnitOfWork unitOfWork,
    IOutbox outbox,
    IRequestContext caller,
    IClock clock) : IClaimService
{
    public async Task<Result<CaseloadPageDto>> GetCaseloadAsync(ClaimListQueryDto query, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        if (caller.UserId is not { } userId || caller.Role is not { } role) return Error.Unauthorized("Sign in required.");
        if (RequestValidators.Validate(query) is { } invalid) return invalid;

        var criteria = new CaseloadCriteria(
            userId, role, query.View,
            query.Status?.Distinct().ToArray() ?? [],
            query.Priority?.Distinct().ToArray() ?? [],
            query.LineOfBusiness, query.Sla,
            string.IsNullOrWhiteSpace(query.Q) ? null : query.Q.Trim(),
            query.SortBy, query.SortDirection, query.Page, query.PageSize, clock.UtcNow);

        var result = await queries.GetCaseloadAsync(criteria, cancellationToken).ConfigureAwait(false);
        return ClaimMapping.ToPage(result, criteria);
    }

    public async Task<Result<ClaimDetailDto>> GetAsync(Guid claimId, CancellationToken cancellationToken)
    {
        var claim = await claims.GetDetailAsync(claimId, cancellationToken).ConfigureAwait(false);
        if (claim is null || !ClaimAccess.CanRead(caller, claim.MarketCode, claim.AssignedAdjuster?.SupervisorId))
        {
            return Error.NotFound("Claim", claimId);
        }
        return ClaimMapping.ToDetail(claim, ClaimAccess.CanWork(caller, claim.AssignedAdjusterId), clock.UtcNow);
    }

    public async Task<Result<ClaimDetailDto>> TransitionAsync(
        Guid claimId, TransitionRequestDto request, int? expectedVersion, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (RequestValidators.Validate(request) is { } invalid) return invalid;

        var claim = await claims.GetForUpdateAsync(claimId, cancellationToken).ConfigureAwait(false);
        if (claim is null || !ClaimAccess.CanRead(caller, claim.MarketCode, claim.AssignedAdjuster?.SupervisorId))
        {
            return Error.NotFound("Claim", claimId);
        }
        if (!ClaimAccess.CanWork(caller, claim.AssignedAdjusterId)) return Error.Forbidden(ClaimMapping.NotAssignedReason);
        if (expectedVersion is null) return Error.VersionRequired();
        if (expectedVersion != claim.Version) return Error.StaleVersion();

        var financials = FinancialCalculator.Calculate(claim.ReserveTransactions, claim.Payments);
        var reason = string.IsNullOrWhiteSpace(request.Reason) ? null : request.Reason.Trim();
        var (outcome, domainError) = ClaimStateMachine.Evaluate(ClaimMapping.ToTransitionContext(claim, financials), request.ToStatus, reason);
        if (domainError is not null)
        {
            return domainError.Code == "claim.transition.reason_required"
                ? Error.Validation(domainError.Code, domainError.Message, new Dictionary<string, string[]> { ["reason"] = [domainError.Message] })
                : Error.FromDomain(domainError);
        }

        var now = clock.UtcNow;
        var from = claim.Status;
        claim.Status = outcome!.NewStatus;
        claim.PendingWith = outcome.NewPendingWith;
        claim.SlaDueAt = SlaPolicy.DueAt(claim.Priority, now); // "next action due" restarts at every status change
        claim.ClosedAt = claim.Status == ClaimStatus.Closed ? now : null;
        outbox.Enqueue(new ClaimStatusChanged(claim.Id, from, claim.Status));

        try
        {
            await unitOfWork.SaveChangesAsync(new AuditInfo("ClaimStatusChanged", reason), cancellationToken).ConfigureAwait(false);
        }
        catch (ConcurrencyConflictException)
        {
            return Error.StaleVersion();
        }

        return await GetAsync(claimId, cancellationToken).ConfigureAwait(false);
    }

    public async Task<Result<NoteDto>> AddNoteAsync(Guid claimId, AddNoteRequestDto request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (caller.UserId is not { } userId) return Error.Unauthorized("Sign in required.");

        var access = await claims.GetAccessInfoAsync(claimId, cancellationToken).ConfigureAwait(false);
        if (access is null || !ClaimAccess.CanRead(caller, access)) return Error.NotFound("Claim", claimId);
        if (RequestValidators.Validate(request) is { } invalid) return invalid;

        var note = new ClaimNote { ClaimId = claimId, Body = request.Body.Trim(), CreatedById = userId, CreatedAt = clock.UtcNow };
        claims.AddNote(note);
        await unitOfWork.SaveChangesAsync(new AuditInfo("NoteAdded"), cancellationToken).ConfigureAwait(false);
        return ClaimMapping.ToDto(note, caller.DisplayName ?? "Unknown user");
    }

    /// <summary>Notes are short and few per claim; the newest are what an adjuster reads.</summary>
    public const int MaxNotes = 200;

    public async Task<Result<IReadOnlyList<NoteDto>>> GetNotesAsync(Guid claimId, CancellationToken cancellationToken)
    {
        if (caller.UserId is null) return Error.Unauthorized("Sign in required.");

        var access = await claims.GetAccessInfoAsync(claimId, cancellationToken).ConfigureAwait(false);
        if (access is null || !ClaimAccess.CanRead(caller, access)) return Error.NotFound("Claim", claimId);

        var rows = await queries.GetNotesAsync(claimId, MaxNotes, cancellationToken).ConfigureAwait(false);
        return rows.Select(ClaimMapping.ToDto).ToList();
    }
}
