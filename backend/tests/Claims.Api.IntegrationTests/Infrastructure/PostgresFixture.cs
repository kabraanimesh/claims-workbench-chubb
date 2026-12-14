using Claims.Api.Application.Interfaces;
using Claims.Api.Infrastructure;
using Claims.Api.Infrastructure.Persistence.Seeding;
using Claims.Models.Enums;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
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

    private WebApplicationFactory<Program>? _api;

    public string ConnectionString => _container.GetConnectionString();

    /// <summary>The real API host (all middleware, auth and DI) pointed at the test database.</summary>
    public WebApplicationFactory<Program> Api => _api ??= new WebApplicationFactory<Program>().WithWebHostBuilder(host => host
        .UseSetting("ConnectionStrings:Claims", ConnectionString)
        .UseSetting("Database:MigrateAndSeedOnStartup", "false") // the fixture already migrated and seeded
        .UseSetting("Auth:LoginAttemptsPerMinute", "1000")
        .UseSetting("Serilog:MinimumLevel:Default", "Warning"));

    public async Task InitializeAsync()
    {
        await _container.StartAsync();
        await using var services = BuildServices();
        await using var scope = services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<DatabaseInitializer>().InitializeAsync();
    }

    public async Task DisposeAsync()
    {
        if (_api is not null) await _api.DisposeAsync();
        await _container.DisposeAsync();
    }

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
    public string? DisplayName => null;
}
