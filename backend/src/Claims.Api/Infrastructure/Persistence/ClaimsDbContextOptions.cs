using Microsoft.EntityFrameworkCore;

namespace Claims.Api.Infrastructure.Persistence;

/// <summary>One place for provider options so runtime and design-time (dotnet ef) build identical models.</summary>
internal static class ClaimsDbContextOptions
{
    public const string ConnectionStringName = "Claims";

    public const string DevelopmentConnectionString =
        "Host=localhost;Port=5432;Database=claims;Username=claims_owner;Password=claims_dev_password";

    public static DbContextOptionsBuilder Configure(DbContextOptionsBuilder builder, string connectionString) =>
        builder
            .UseNpgsql(connectionString, npgsql => npgsql.MigrationsHistoryTable("__ef_migrations_history"))
            .UseSnakeCaseNamingConvention();
}
