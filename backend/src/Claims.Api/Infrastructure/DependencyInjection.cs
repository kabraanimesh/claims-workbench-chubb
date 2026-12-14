using Claims.Api.Application.Interfaces;
using Claims.Api.Infrastructure.Common;
using Claims.Api.Infrastructure.Notifications;
using Claims.Api.Infrastructure.Outbox;
using Claims.Api.Infrastructure.Persistence;
using Claims.Api.Infrastructure.Persistence.Interceptors;
using Claims.Api.Infrastructure.Persistence.Queries;
using Claims.Api.Infrastructure.Persistence.Repositories;
using Claims.Api.Infrastructure.Persistence.Seeding;
using Claims.Api.Infrastructure.Security;
using Claims.Api.Infrastructure.Storage;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Claims.Api.Infrastructure;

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
        services.AddScoped<IClaimRepository, ClaimRepository>();
        services.AddScoped<IUserRepository, UserRepository>();
        services.AddScoped<IDocumentRepository, DocumentRepository>();
        services.AddScoped<IPartnerRepository, PartnerRepository>();
        services.AddScoped<IClaimQueries, ClaimQueries>();
        services.AddScoped<ITimelineQueries, TimelineQueries>();
        services.AddSingleton<IPasswordVerifier, PasswordVerifier>();
        services.AddScoped<DatabaseInitializer>();

        // Document storage is created on first use, so hosts that never touch documents (the worker) need no settings.
        services.Configure<StorageOptions>(configuration.GetSection(StorageOptions.SectionName));
        services.AddSingleton<IBlobStorage, S3BlobStorage>();

        // Readiness = the database answers. Liveness has no checks (the process is up).
        services.AddHealthChecks().AddDbContextCheck<ClaimsDbContext>("database", tags: ["ready"]);

        return services;
    }

    /// <summary>
    /// The worker side: outbox dispatcher (SKIP LOCKED + LISTEN) and the stub notification channel. Handlers come from
    /// <c>AddOutboxHandlers</c> in Application.
    /// </summary>
    public static IServiceCollection AddOutboxProcessing(this IServiceCollection services, IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(configuration);
        services.AddSingleton(configuration.GetSection(OutboxOptions.SectionName).Get<OutboxOptions>() ?? new OutboxOptions());
        services.AddSingleton(configuration.GetSection(StubNotificationOptions.SectionName).Get<StubNotificationOptions>() ?? new StubNotificationOptions());
        services.AddSingleton<INotificationChannel, StubNotificationChannel>();
        services.AddSingleton<OutboxProcessor>();
        return services;
    }
}
