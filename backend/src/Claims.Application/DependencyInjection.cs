using Microsoft.Extensions.DependencyInjection;

namespace Claims.Application;

public static class DependencyInjection
{
    /// <summary>Registers application services (use cases), validators and mappers.</summary>
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        // Services are registered here as they are added (phase 2 onwards).
        return services;
    }
}
