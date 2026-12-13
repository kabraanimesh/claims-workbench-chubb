using Claims.Application.Interfaces;
using Claims.Infrastructure.Common;
using Claims.Infrastructure.Persistence;
using Claims.Infrastructure.Persistence.Interceptors;
using Claims.Infrastructure.Persistence.Seeding;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Claims.Infrastructure;

public static class DependencyInjection
{
    /// <summary>
    /// Registers persistence (EF Core DbContext, unit of work, outbox, audit interceptor), clock and seeding.
    /// Called only from composition roots (Claims.Api and Claims.Worker Program.cs). Hosts that have a real user
    /// register their own <see cref="IRequestContext"/> first; otherwise the system context is used.
    /// </summary>
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(configuration);

        var connectionString = configuration.GetConnectionString(ClaimsDbContextOptions.ConnectionStringName)
            ?? throw new InvalidOperationException(
                $"Connection string '{ClaimsDbContextOptions.ConnectionStringName}' is not configured.");

        services.TryAddScoped<IRequestContext, SystemRequestContext>();
        services.AddSingleton<IClock, SystemClock>();
        services.AddScoped<AuditInterceptor>();

        services.AddDbContext<ClaimsDbContext>((sp, options) =>
            ClaimsDbContextOptions.Configure(options, connectionString)
                .AddInterceptors(sp.GetRequiredService<AuditInterceptor>()));

        services.AddScoped<IUnitOfWork, UnitOfWork>();
        services.AddScoped<IOutbox, EfOutbox>();
        services.AddScoped<DatabaseInitializer>();

        return services;
    }
}
