using System.Collections.Concurrent;
using Claims.Api.Application.Interfaces;
using Claims.Api.Infrastructure.Outbox;
using Claims.Api.Infrastructure.Persistence;
using Claims.Models.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Claims.Api.IntegrationTests.Infrastructure;

[Collection(PostgresDatabase.Name)]
public class OutboxProcessorTests(PostgresFixture fixture)
{
    private sealed class CountingHandler(ConcurrentBag<string> seen) : IOutboxHandler
    {
        public string EventType => "RaceTestEvent";

        public async Task<OutboxOutcome> HandleAsync(string payload, CancellationToken cancellationToken)
        {
            seen.Add(payload);
            await Task.Delay(5, cancellationToken); // widen the window for the two workers to collide
            return OutboxOutcome.Done;
        }
    }

    [Fact]
    public async Task Two_dispatchers_never_process_the_same_row()
    {
        var ids = Enumerable.Range(0, 60).Select(_ => Guid.CreateVersion7()).ToList();
        await using (var services = fixture.BuildServices())
        {
            await using var scope = services.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<ClaimsDbContext>();
            var now = DateTimeOffset.UtcNow.AddSeconds(-1);
            db.OutboxMessages.AddRange(ids.Select(id => new OutboxMessage
            {
                Id = id, Type = "RaceTestEvent", Payload = $"\"{id}\"", OccurredAt = now, AvailableAt = now,
            }));
            await db.SaveChangesAsync();
        }

        var seen = new ConcurrentBag<string>();
        void Configure(IServiceCollection s) => s.AddScoped<IOutboxHandler>(_ => new CountingHandler(seen));
        var small = new Dictionary<string, string?> { ["Outbox:BatchSize"] = "5" };
        await using var first = fixture.BuildWorkerServices(small, Configure);
        await using var second = fixture.BuildWorkerServices(small, Configure);

        async Task Drain(ServiceProvider worker)
        {
            var processor = worker.GetRequiredService<OutboxProcessor>();
            while (await processor.ProcessBatchAsync(default) > 0)
            {
            }
        }
        await Task.WhenAll(Drain(first), Drain(second));

        var handled = seen.Select(p => Guid.Parse(p.Trim('"'))).Where(ids.Contains).ToList();
        Assert.Equal(ids.Count, handled.Count);
        Assert.Equal(ids.Order(), handled.Order());

        await using var check = fixture.BuildServices();
        await using var checkScope = check.CreateAsyncScope();
        var rows = await checkScope.ServiceProvider.GetRequiredService<ClaimsDbContext>().OutboxMessages.AsNoTracking()
            .Where(o => ids.Contains(o.Id)).ToListAsync();
        Assert.All(rows, r => Assert.True(r.ProcessedAt is not null && r.LockedBy is null && r.Attempts == 1));
    }
}
