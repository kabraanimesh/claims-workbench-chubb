using Claims.Application.Interfaces;
using Claims.Infrastructure;
using Claims.Infrastructure.Persistence.Seeding;
using Claims.Models.Enums;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Testcontainers.PostgreSql;

namespace Claims.Api.IntegrationTests.Infrastructure;

/// <summary>
/// One throwaway PostgreSQL 17 container per test run, migrated and seeded exactly like a developer machine.
/// Requires Docker.
/// </summary>
public sealed class PostgresFixture : IAsyncLifetime
{
    private readonly PostgreSqlContainer _container = new PostgreSqlBuilder("postgres:17-alpine").Build();

    public string ConnectionString => _container.GetConnectionString();

    public async Task InitializeAsync()
    {
        await _container.StartAsync();
        await using var services = BuildServices();
        await using var scope = services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<DatabaseInitializer>().InitializeAsync();
    }

    public Task DisposeAsync() => _container.DisposeAsync().AsTask();

    /// <summary>Builds the real Infrastructure registrations against the container, acting as the given user.</summary>
    public ServiceProvider BuildServices(IRequestContext? requestContext = null)
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { ["ConnectionStrings:Claims"] = ConnectionString })
            .Build();

        var services = new ServiceCollection();
        services.AddLogging();
        if (requestContext is not null)
        {
            services.AddScoped(_ => requestContext);
        }
        services.AddInfrastructure(configuration);
        return services.BuildServiceProvider();
    }
}

[CollectionDefinition(Name)]
public sealed class PostgresDatabase : ICollectionFixture<PostgresFixture>
{
    public const string Name = "postgres";
}

public sealed record TestRequestContext(Guid? UserId, UserRole? Role = UserRole.Adjuster, string? MarketCode = null) : IRequestContext
{
    public string CorrelationId { get; } = $"test-{Guid.NewGuid():N}";
    public bool IsSystem => UserId is null;
}
