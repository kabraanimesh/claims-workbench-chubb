using Claims.Api.Auth;
using Claims.Api.Http;
using Claims.Api.Application.Dtos.Partners;
using Claims.Api.Application.Services.Partners;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Claims.Api.Controllers;

/// <summary>Partner repairers and assigning them to claims.</summary>
[ApiController]
[Route("api/v1")]
[Authorize]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
public sealed class RepairersController(IRepairerService repairers) : ControllerBase
{
    /// <summary>Active repairers, best rated first. <c>specialism</c> Motor or Property includes repairers that do both.</summary>
    [HttpGet("repairers")]
    [ProducesResponseType<IReadOnlyList<RepairerDto>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<IReadOnlyList<RepairerDto>>> List([FromQuery] RepairerQueryDto query, CancellationToken cancellationToken) =>
        this.ToActionResult(await repairers.ListAsync(query, cancellationToken));

    /// <summary>Assign a repairer to the claim, replacing the current one. The repairer must serve the claim's market and line of business.</summary>
    [HttpPost("claims/{id:guid}/repair-assignments")]
    [Authorize(Roles = Roles.Adjuster)]
    [ProducesResponseType<RepairAssignmentDto>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<RepairAssignmentDto>> Assign(Guid id, AssignRepairerRequestDto request, CancellationToken cancellationToken) =>
        this.ToActionResult(await repairers.AssignAsync(id, request, cancellationToken),
            assignment => StatusCode(StatusCodes.Status201Created, assignment));
}
