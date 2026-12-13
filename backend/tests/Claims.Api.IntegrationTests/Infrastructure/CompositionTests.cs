using Claims.Worker;
using Microsoft.Extensions.Hosting;

namespace Claims.Api.IntegrationTests.Infrastructure;

public class CompositionTests
{
    [Fact]
    public void The_worker_host_can_resolve_everything_it_registers()
    {
        // Development turns on ValidateOnBuild, so a missing dependency fails here instead of at deploy time.
        var builder = WorkerHost.CreateBuilder(
        [
            "--environment", "Development",
            "--ConnectionStrings:Claims", "Host=localhost;Database=unused",
        ]);

        using var host = builder.Build();

        Assert.NotNull(host.Services.GetService(typeof(IHostedService)));
    }
}
