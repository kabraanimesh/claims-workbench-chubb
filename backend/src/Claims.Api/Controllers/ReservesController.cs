using Claims.Api.Auth;
using Claims.Api.Http;
using Claims.Api.Application.Dtos.Reserves;
using Claims.Api.Application.Services.Reserves;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Claims.Api.Controllers;

/// <summary>Supervisor decisions on reserve changes above an adjuster's authority (no UI yet — API only).</summary>
[ApiController]
[Route("api/v1/reserves")]
[Authorize(Roles = Roles.Supervisor)]
[ProducesResponseType<ReserveDecisionDto>(StatusCodes.Status200OK)]
[ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
public sealed class ReservesController(IReserveService reserves) : ControllerBase
{
    [HttpPost("{id:guid}/approve")]
    public async Task<ActionResult<ReserveDecisionDto>> Approve(Guid id, ReserveDecisionRequestDto request, CancellationToken cancellationToken) =>
        this.ToActionResult(await reserves.ApproveAsync(id, request, cancellationToken));

    /// <summary>Reject with a note explaining why; the adjuster sees it on the claim.</summary>
    [HttpPost("{id:guid}/reject")]
    public async Task<ActionResult<ReserveDecisionDto>> Reject(Guid id, ReserveDecisionRequestDto request, CancellationToken cancellationToken) =>
        this.ToActionResult(await reserves.RejectAsync(id, request, cancellationToken));
}
