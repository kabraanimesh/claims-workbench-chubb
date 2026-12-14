using Claims.Api.Auth;
using Claims.Api.Http;
using Claims.Api.Application.Dtos.Claims;
using Claims.Api.Application.Services.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Claims.Api.Controllers;

[ApiController]
[Route("api/v1/claims")]
[Authorize]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
public sealed class ClaimsController(IClaimService claims, ITimelineService timeline) : ControllerBase
{
    /// <summary>The caller's caseload: tab view, filters, search, sort and paging.</summary>
    [HttpGet]
    [ProducesResponseType<CaseloadPageDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<CaseloadPageDto>> List([FromQuery] ClaimListQueryDto query, CancellationToken cancellationToken) =>
        this.ToActionResult(await claims.GetCaseloadAsync(query, cancellationToken));

    /// <summary>Claim workspace header. The ETag carries the version to send back as If-Match.</summary>
    [HttpGet("{id:guid}")]
    [ProducesResponseType<ClaimDetailDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ClaimDetailDto>> Get(Guid id, CancellationToken cancellationToken) =>
        this.ToActionResult(await claims.GetAsync(id, cancellationToken), WithETag);

    /// <summary>Move the claim through its lifecycle. Requires If-Match with the current ETag.</summary>
    [HttpPost("{id:guid}/transitions")]
    [Authorize(Roles = Roles.Adjuster)]
    [ProducesResponseType<ClaimDetailDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status412PreconditionFailed)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status428PreconditionRequired)]
    public async Task<ActionResult<ClaimDetailDto>> Transition(Guid id, TransitionRequestDto request, CancellationToken cancellationToken) =>
        this.ToActionResult(await claims.TransitionAsync(id, request, ETags.ParseIfMatch(Request), cancellationToken), WithETag);

    /// <summary>Add an internal note to the claim.</summary>
    [HttpPost("{id:guid}/notes")]
    [ProducesResponseType<NoteDto>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<NoteDto>> AddNote(Guid id, AddNoteRequestDto request, CancellationToken cancellationToken) =>
        this.ToActionResult(await claims.AddNoteAsync(id, request, cancellationToken), note => StatusCode(StatusCodes.Status201Created, note));

    /// <summary>The claim's internal notes, newest first.</summary>
    [HttpGet("{id:guid}/notes")]
    [ProducesResponseType<IReadOnlyList<NoteDto>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<IReadOnlyList<NoteDto>>> Notes(Guid id, CancellationToken cancellationToken) =>
        this.ToActionResult(await claims.GetNotesAsync(id, cancellationToken));

    /// <summary>Activity history from the audit log, newest first. Page with the returned cursor.</summary>
    [HttpGet("{id:guid}/timeline")]
    [ProducesResponseType<TimelinePageDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<TimelinePageDto>> Timeline(Guid id, [FromQuery] string? cursor, [FromQuery] int? limit, CancellationToken cancellationToken) =>
        this.ToActionResult(await timeline.GetAsync(id, cursor, limit, cancellationToken));

    private OkObjectResult WithETag(ClaimDetailDto claim)
    {
        Response.Headers.ETag = ETags.For(claim.Version);
        return Ok(claim);
    }
}
