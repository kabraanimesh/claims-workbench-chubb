using Claims.Api.Application.Common;
using Claims.Api.Application.Dtos.Common;
using Claims.Api.Application.Dtos.Partners;
using Claims.Api.Application.Interfaces;
using Claims.Api.Application.Mapping;
using Claims.Api.Application.Security;
using Claims.Api.Domain.Rules;
using Claims.Models.Entities;
using Claims.Models.Enums;

namespace Claims.Api.Application.Services.Partners;

public interface IRepairerService
{
    Task<Result<IReadOnlyList<RepairerDto>>> ListAsync(RepairerQueryDto query, CancellationToken cancellationToken);

    /// <summary>Assigns (or changes) the claim's repairer; the previous assignment is cancelled.</summary>
    Task<Result<RepairAssignmentDto>> AssignAsync(Guid claimId, AssignRepairerRequestDto request, CancellationToken cancellationToken);
}

internal sealed class RepairerService(
    IClaimRepository claims,
    IPartnerRepository partners,
    IUnitOfWork unitOfWork,
    IRequestContext caller,
    IClock clock) : IRepairerService
{
    public async Task<Result<IReadOnlyList<RepairerDto>>> ListAsync(RepairerQueryDto query, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        if (caller.UserId is null) return Error.Unauthorized("Sign in required.");
        if (query.Specialism is { } s && !Enum.IsDefined(s))
        {
            return Error.Validation("repairer.specialism", "Unknown specialism.", new Dictionary<string, string[]> { ["specialism"] = ["Unknown specialism."] });
        }

        var market = string.IsNullOrWhiteSpace(query.Market) ? null : query.Market.Trim().ToUpperInvariant();
        var repairers = await partners.ListRepairersAsync(query.Specialism, market, cancellationToken).ConfigureAwait(false);
        return repairers.Select(PartnerMapping.ToDto).ToList();
    }

    public async Task<Result<RepairAssignmentDto>> AssignAsync(Guid claimId, AssignRepairerRequestDto request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (caller.UserId is not { } userId) return Error.Unauthorized("Sign in required.");

        var access = await claims.GetAccessInfoAsync(claimId, cancellationToken).ConfigureAwait(false);
        if (access is null || !ClaimAccess.CanRead(caller, access)) return Error.NotFound("Claim", claimId);
        if (!ClaimAccess.CanWork(caller, access.AssignedAdjusterId)) return Error.Forbidden(ClaimMapping.NotAssignedReason);

        var claim = await partners.GetClaimInfoAsync(claimId, cancellationToken).ConfigureAwait(false) ?? throw new InvalidOperationException("Claim vanished.");
        if (RepairerRules.CheckClaimOpen(claim.Status) is { } closed) return Error.FromDomain(closed);

        var repairer = await partners.GetRepairerAsync(request.RepairerId, cancellationToken).ConfigureAwait(false);
        if (repairer is null || !repairer.IsActive) return RepairerError("repairer.not_found", "Choose an active repairer.");
        if (!string.Equals(repairer.MarketCode, claim.MarketCode, StringComparison.Ordinal))
        {
            return RepairerError("repairer.wrong_market", $"{repairer.Name} doesn't operate in this claim's market.");
        }
        var wanted = RepairerRules.SpecialismFor(claim.LineOfBusiness);
        if (!RepairerRules.Serves(repairer.Specialism, wanted))
        {
            return RepairerError("repairer.wrong_specialism", $"{repairer.Name} doesn't repair {wanted.ToString().ToLowerInvariant()} claims.");
        }

        var current = await partners.GetCurrentAssignmentAsync(claimId, cancellationToken).ConfigureAwait(false);
        if (current is not null && current.RepairerId == repairer.Id && current.Status != AssignmentStatus.Completed)
        {
            return Error.Conflict("repairer.already_assigned", $"{repairer.Name} is already the repairer on this claim.");
        }
        if (current is { Status: not AssignmentStatus.Completed }) current.Status = AssignmentStatus.Cancelled;

        var assignment = new RepairAssignment
        {
            ClaimId = claimId,
            RepairerId = repairer.Id,
            Status = AssignmentStatus.Assigned,
            Currency = claim.Currency,
            AssignedById = userId,
            AssignedAt = clock.UtcNow,
        };
        partners.AddAssignment(assignment);
        await unitOfWork.SaveChangesAsync(
            new AuditInfo("RepairerAssigned", Details: new Dictionary<string, object?> { ["RepairerName"] = repairer.Name }),
            cancellationToken).ConfigureAwait(false);

        return PartnerMapping.ToDto(assignment, repairer, new UserSummaryDto(userId, caller.DisplayName ?? "Unknown user"));
    }

    private static Error RepairerError(string code, string message) =>
        Error.Validation(code, message, new Dictionary<string, string[]> { ["repairerId"] = [message] });
}
