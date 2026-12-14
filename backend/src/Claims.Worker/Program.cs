using Claims.Api.Application;
using Claims.Api.Infrastructure;
using Claims.Api.Infrastructure.Outbox;

namespace Claims.Worker;

/// <summary>Composition root for the separately scaled worker process (ADR 0001).</summary>
public static class WorkerHost
{
    public static async Task Main(string[] args) => await CreateBuilder(args).Build().RunAsync().ConfigureAwait(false);

    /// <summary>
    /// Persistence, the outbox handlers and the dispatcher. The HTTP use cases (AddApplication) are deliberately not
    /// registered: they need request-scoped services (JWT issuer, caller identity) that a worker doesn't have.
    /// Run as many copies as needed: rows are claimed with FOR UPDATE SKIP LOCKED.
    /// </summary>
    public static HostApplicationBuilder CreateBuilder(string[] args)
    {
        var builder = Host.CreateApplicationBuilder(args);
        builder.Services.AddInfrastructure(builder.Configuration);
        builder.Services.AddOutboxHandlers(builder.Configuration);
        builder.Services.AddOutboxProcessing(builder.Configuration);
        builder.Services.AddHostedService<OutboxDispatcher>();
        return builder;
    }
}
