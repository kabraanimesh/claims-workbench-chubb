using Claims.Api.Application;
using Claims.Api.Application.Interfaces;
using Claims.Api.Infrastructure;
using Claims.Api.Infrastructure.Persistence.Seeding;
using Claims.Models.Enums;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using BasicAWSCredentials = Amazon.Runtime.BasicAWSCredentials;
using Amazon.S3;
using DotNet.Testcontainers.Builders;
using DotNet.Testcontainers.Containers;
using Testcontainers.PostgreSql;

namespace Claims.Api.IntegrationTests.Infrastructure;

/// <summary>
/// One throwaway PostgreSQL 17 container (migrated and seeded exactly like a developer machine) and one MinIO
/// container with the documents bucket, per test run. Requires Docker.
/// </summary>
public sealed class PostgresFixture : IAsyncLifetime
{
    private readonly PostgreSqlContainer _container = new PostgreSqlBuilder("postgres:17-alpine").Build();
    // A plain container: the MinIO module and the PostgreSQL module ship on different release trains.
    private const string MinioUser = "test_minio";
    private const string MinioPassword = "test_minio_password";
    private readonly IContainer _minio = new ContainerBuilder("minio/minio:latest")
        .WithCommand("server", "/data")
        .WithEnvironment("MINIO_ROOT_USER", MinioUser)
        .WithEnvironment("MINIO_ROOT_PASSWORD", MinioPassword)
        .WithPortBinding(9000, assignRandomHostPort: true)
        .WithWaitStrategy(Wait.ForUnixContainer().UntilHttpRequestIsSucceeded(r => r.ForPort(9000).ForPath("/minio/health/ready")))
        .Build();

    public const string Bucket = "claim-documents";

    private string MinioUrl => $"http://{_minio.Hostname}:{_minio.GetMappedPublicPort(9000)}";

    private WebApplicationFactory<Program>? _api;

    public string ConnectionString => _container.GetConnectionString();

    /// <summary>The real API host (all middleware, auth and DI) pointed at the test database.</summary>
    public WebApplicationFactory<Program> Api => _api ??= new WebApplicationFactory<Program>().WithWebHostBuilder(host => host
        .UseSetting("ConnectionStrings:Claims", ConnectionString)
        .UseSetting("Database:MigrateAndSeedOnStartup", "false") // the fixture already migrated and seeded
        .UseSetting("Auth:LoginAttemptsPerMinute", "1000")
        .UseSetting("Serilog:MinimumLevel:Default", "Warning")
        .UseSetting("Storage:ServiceUrl", MinioUrl)
        .UseSetting("Storage:AccessKey", MinioUser)
        .UseSetting("Storage:SecretKey", MinioPassword)
        .UseSetting("Storage:Bucket", Bucket));

    public async Task InitializeAsync()
    {
        await Task.WhenAll(_container.StartAsync(), _minio.StartAsync());
        using (var s3 = new AmazonS3Client(new BasicAWSCredentials(MinioUser, MinioPassword),
            new AmazonS3Config { ServiceURL = MinioUrl, ForcePathStyle = true, AuthenticationRegion = "us-east-1" }))
        {
            await s3.PutBucketAsync(Bucket);
        }
        await using var services = BuildServices();
        await using var scope = services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<DatabaseInitializer>().InitializeAsync();
    }

    public async Task DisposeAsync()
    {
        if (_api is not null) await _api.DisposeAsync();
        await _container.DisposeAsync();
        await _minio.DisposeAsync();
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

    /// <summary>What the worker host registers (outbox processing and handlers), against the container.</summary>
    public ServiceProvider BuildWorkerServices(IDictionary<string, string?>? settings = null, Action<IServiceCollection>? configure = null)
    {
        var values = new Dictionary<string, string?> { ["ConnectionStrings:Claims"] = ConnectionString };
        foreach (var (key, value) in settings ?? new Dictionary<string, string?>()) values[key] = value;
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(values).Build();

        var services = new ServiceCollection();
        services.AddLogging();
        services.AddInfrastructure(configuration);
        services.AddOutboxHandlers(configuration);
        services.AddOutboxProcessing(configuration);
        configure?.Invoke(services);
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
