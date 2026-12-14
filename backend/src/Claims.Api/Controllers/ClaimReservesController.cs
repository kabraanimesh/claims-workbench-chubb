using Claims.Api.Auth;
using Claims.Api.Http;
using Claims.Api.Application.Dtos.Reserves;
using Claims.Api.Application.Services.Reserves;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Claims.Api.Controllers;

/// <summary>A claim's reserves: the ledger, and changes by the assigned adjuster.</summary>
[ApiController]
[Route("api/v1/claims/{id:guid}/reserves")]
[Authorize]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
public sealed class ClaimReservesController(IReserveService reserves) : ControllerBase
{
    /// <summary>The reserve ledger, newest first, with the categories this claim can carry and the caller's authority.</summary>
    [HttpGet]
    [ProducesResponseType<ReserveLedgerDto>(StatusCodes.Status200OK)]
    public async Task<ActionResult<ReserveLedgerDto>> Ledger(Guid id, CancellationToken cancellationToken) =>
        this.ToActionResult(await reserves.GetLedgerAsync(id, cancellationToken));

    /// <summary>
    /// Set a category's reserve to a new total. Requires If-Match with the claim's ETag. Within the adjuster's
    /// authority the change is approved at once; above it, it waits for the supervisor and the claim is pending with them.
    /// </summary>
    [HttpPost]
    [Authorize(Roles = Roles.Adjuster)]
    [ProducesResponseType<ReserveChangeResultDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status412PreconditionFailed)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status428PreconditionRequired)]
    public async Task<ActionResult<ReserveChangeResultDto>> Change(Guid id, ReserveChangeRequestDto request, CancellationToken cancellationToken) =>
        this.ToActionResult(await reserves.RequestChangeAsync(id, request, ETags.ParseIfMatch(Request), cancellationToken), result =>
        {
            Response.Headers.ETag = ETags.For(result.Claim.Version);
            return Ok(result);
        });
}
