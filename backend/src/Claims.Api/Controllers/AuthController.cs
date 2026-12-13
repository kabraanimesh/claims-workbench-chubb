using Claims.Api.Http;
using Claims.Api.Application.Dtos.Auth;
using Claims.Api.Application.Services.Auth;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace Claims.Api.Controllers;

[ApiController]
[Route("api/v1")]
public sealed class AuthController(IAuthService auth) : ControllerBase
{
    /// <summary>Exchange username and password for an access token.</summary>
    [HttpPost("auth/login")]
    [AllowAnonymous]
    [EnableRateLimiting(RateLimitPolicies.Login)]
    [ProducesResponseType<LoginResponseDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status429TooManyRequests)]
    public async Task<ActionResult<LoginResponseDto>> Login(LoginRequestDto request, CancellationToken cancellationToken) =>
        this.ToActionResult(await auth.LoginAsync(request, cancellationToken));

    /// <summary>The signed-in user: role, market, currency and reserve authority.</summary>
    [HttpGet("me")]
    [Authorize]
    [ProducesResponseType<CurrentUserDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<CurrentUserDto>> Me(CancellationToken cancellationToken) =>
        this.ToActionResult(await auth.GetCurrentUserAsync(cancellationToken));
}
