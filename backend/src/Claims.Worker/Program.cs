using Claims.Api.Infrastructure;

namespace Claims.Worker;

/// <summary>Composition root for the separately scaled worker process (ADR 0001).</summary>
public static class WorkerHost
{
    public static async Task Main(string[] args) => await CreateBuilder(args).Build().RunAsync().ConfigureAwait(false);

    /// <summary>
    /// Persistence plus the outbox dispatcher only. The HTTP use cases (AddApplication) are deliberately not
    /// registered: they need request-scoped services (JWT issuer, caller identity) that a worker doesn't have.
    /// Outbox handlers are registered here as they arrive (phase 7).
    /// </summary>
    public static HostApplicationBuilder CreateBuilder(string[] args)
    {
        var builder = Host.CreateApplicationBuilder(args);
        builder.Services.AddInfrastructure(builder.Configuration);
        builder.Services.AddHostedService<OutboxDispatcher>();
        return builder;
    }
}
