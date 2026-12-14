using System.Security.Claims;
using Claims.Api.Http;
using Claims.Api.Application.Interfaces;
using Claims.Models.Enums;

namespace Claims.Api.Auth;

/// <summary>The caller, from the validated JWT only — never from the request body.</summary>
internal sealed class HttpRequestContext(IHttpContextAccessor accessor) : IRequestContext
{
    private ClaimsPrincipal? Principal => accessor.HttpContext?.User;

    public Guid? UserId => Guid.TryParse(Principal?.FindFirstValue(JwtClaimNames.Subject), out var id) ? id : null;

    public UserRole? Role => Enum.TryParse<UserRole>(Principal?.FindFirstValue(JwtClaimNames.Role), out var role) ? role : null;

    public string? MarketCode => Principal?.FindFirstValue(JwtClaimNames.Market);

    public string? DisplayName => Principal?.FindFirstValue(JwtClaimNames.Name);

    public string CorrelationId => accessor.HttpContext is { } context
        ? CorrelationIdMiddleware.Get(context)
        : _fallbackCorrelationId;

    public bool IsSystem => false;

    private readonly string _fallbackCorrelationId = Guid.NewGuid().ToString("N");
}
