using Claims.Api.Auth;
using Claims.Api.Http;
using Claims.Api.Application.Dtos.Documents;
using Claims.Api.Application.Services.Documents;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Claims.Api.Controllers;

/// <summary>Claim documents: list, upload and short-lived download links.</summary>
[ApiController]
[Route("api/v1")]
[Authorize]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
public sealed class DocumentsController(IDocumentService documents) : ControllerBase
{
    /// <summary>Multipart overhead allowed on top of the largest file.</summary>
    private const long RequestLimit = Claims.Api.Http.UploadLimits.MaxRequestBytes;

    /// <summary>The claim's documents, newest first.</summary>
    [HttpGet("claims/{id:guid}/documents")]
    [ProducesResponseType<IReadOnlyList<DocumentDto>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<IReadOnlyList<DocumentDto>>> List(Guid id, [FromQuery] DocumentListQueryDto query, CancellationToken cancellationToken) =>
        this.ToActionResult(await documents.GetListAsync(id, query, cancellationToken));

    /// <summary>
    /// Upload a file (multipart: <c>file</c>, <c>category</c>). Requires an <c>Idempotency-Key</c> header: repeating a
    /// key returns the first upload (200) instead of storing the file twice (201).
    /// </summary>
    [HttpPost("claims/{id:guid}/documents")]
    [Authorize(Roles = Roles.Adjuster)]
    [Consumes("multipart/form-data")]
    [RequestSizeLimit(RequestLimit)]
    [RequestFormLimits(MultipartBodyLengthLimit = RequestLimit)]
    [ProducesResponseType<DocumentDto>(StatusCodes.Status201Created)]
    [ProducesResponseType<DocumentDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status413PayloadTooLarge)]
    public async Task<ActionResult<DocumentDto>> Upload(
        Guid id,
        [FromForm] DocumentUploadForm form,
        [FromHeader(Name = "Idempotency-Key")] string? idempotencyKey,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(form);
        if (form.File is not { } file)
        {
            return ValidationProblem(new ValidationProblemDetails(new Dictionary<string, string[]> { ["file"] = ["Choose a file to upload."] }));
        }

        await using var content = file.OpenReadStream();
        var result = await documents.UploadAsync(id, new DocumentUploadDto(form.Category, file.FileName, file.Length, content), idempotencyKey, cancellationToken);
        if (!result.IsSuccess) return this.ToProblem(result.Error!);
        var uploaded = result.Value;
        return uploaded.Replayed ? Ok(uploaded.Document) : StatusCode(StatusCodes.Status201Created, uploaded.Document);
    }

    /// <summary>A link to the file that works for five minutes. <c>inline=true</c> opens images and PDFs in place.</summary>
    [HttpGet("documents/{id:guid}/link")]
    [ProducesResponseType<DocumentLinkDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<DocumentLinkDto>> Link(Guid id, [FromQuery] bool inline, CancellationToken cancellationToken) =>
        this.ToActionResult(await documents.GetLinkAsync(id, inline, cancellationToken));
}
