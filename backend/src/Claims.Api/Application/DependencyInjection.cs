using Claims.Api.Application.Services.Auth;
using Claims.Api.Application.Services.Claims;
using Claims.Api.Application.Services.Reserves;
using Claims.Api.Application.Services.Documents;
using Microsoft.Extensions.DependencyInjection;

namespace Claims.Api.Application;

public static class DependencyInjection
{
    /// <summary>Registers application services (use cases).</summary>
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        services.AddScoped<IAuthService, AuthService>();
        services.AddScoped<IClaimService, ClaimService>();
        services.AddScoped<ITimelineService, TimelineService>();
        services.AddScoped<IReserveService, ReserveService>();
        services.AddScoped<IDocumentService, DocumentService>();
        return services;
    }
}
