using Claims.Api.Application.Services.Auth;
using Claims.Api.Application.Services.Claims;
using Claims.Api.Application.Services.Reserves;
using Claims.Api.Application.Services.Documents;
using Claims.Api.Application.Interfaces;
using Claims.Api.Application.Services.Partners;
using Microsoft.Extensions.Configuration;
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
        services.AddScoped<IRepairerService, RepairerService>();
        services.AddScoped<IMessageService, MessageService>();
        return services;
    }

    /// <summary>
    /// Outbox handlers for the worker. Kept apart from <see cref="AddApplication"/>: the worker has no signed-in user,
    /// so it registers only what runs as the system.
    /// </summary>
    public static IServiceCollection AddOutboxHandlers(this IServiceCollection services, IConfiguration configuration)
    {
        var options = configuration.GetSection(DeliveryOptions.SectionName).Get<DeliveryOptions>() ?? new DeliveryOptions();
        services.AddSingleton(options);
        services.AddScoped<IOutboxHandler>(sp => new MessageDeliveryHandler(
            sp.GetRequiredService<IPartnerRepository>(),
            sp.GetRequiredService<INotificationChannel>(),
            sp.GetRequiredService<IUnitOfWork>(),
            sp.GetRequiredService<IOutbox>(),
            sp.GetRequiredService<IClock>(),
            options,
            Random.Shared.NextDouble));
        return services;
    }
}
