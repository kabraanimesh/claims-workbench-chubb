using Claims.Api.Auth;
using Claims.Api.Http;
using Claims.Api.Application.Dtos.Partners;
using Claims.Api.Application.Services.Partners;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Claims.Api.Controllers;

/// <summary>Messages to the claim's repairer. Sending is asynchronous: the worker delivers and records each attempt.</summary>
[ApiController]
[Route("api/v1")]
[Authorize]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
public sealed class MessagesController(IMessageService messages) : ControllerBase
{
    /// <summary>The claim's message thread, oldest first, with delivery status and attempts.</summary>
    [HttpGet("claims/{id:guid}/messages")]
    [ProducesResponseType<IReadOnlyList<MessageDto>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<MessageDto>>> Thread(Guid id, CancellationToken cancellationToken) =>
        this.ToActionResult(await messages.GetThreadAsync(id, cancellationToken));

    /// <summary>
    /// Queue a message to the claim's repairer: <c>202</c> with status Queued. Requires an <c>Idempotency-Key</c>
    /// header; repeating it returns the first message (<c>200</c>) instead of sending twice.
    /// </summary>
    [HttpPost("claims/{id:guid}/messages")]
    [Authorize(Roles = Roles.Adjuster)]
    [ProducesResponseType<MessageDto>(StatusCodes.Status202Accepted)]
    [ProducesResponseType<MessageDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<MessageDto>> Send(
        Guid id,
        SendMessageRequestDto request,
        [FromHeader(Name = "Idempotency-Key")] string? idempotencyKey,
        CancellationToken cancellationToken)
    {
        var result = await messages.SendAsync(id, request, idempotencyKey, cancellationToken);
        if (!result.IsSuccess) return this.ToProblem(result.Error!);
        var sent = result.Value;
        return sent.Replayed ? Ok(sent.Message) : Accepted(sent.Message);
    }

    /// <summary>Queue a failed message again (<c>202</c>), with a fresh set of attempts.</summary>
    [HttpPost("messages/{id:guid}/retry")]
    [Authorize(Roles = Roles.Adjuster)]
    [ProducesResponseType<MessageDto>(StatusCodes.Status202Accepted)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<MessageDto>> Retry(Guid id, CancellationToken cancellationToken) =>
        this.ToActionResult(await messages.RetryAsync(id, cancellationToken), message => Accepted(message));
}
