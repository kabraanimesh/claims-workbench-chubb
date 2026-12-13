using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Claims.Infrastructure;

public static class DependencyInjection
{
    /// <summary>
    /// Registers persistence (EF Core DbContext, repositories, unit of work), blob storage and the
    /// notification channel. Called only from composition roots (Claims.Api and Claims.Worker Program.cs).
    /// </summary>
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(configuration);
        // DbContext, repositories, storage and notification channel are registered here from phase 1.
        return services;
    }
}
