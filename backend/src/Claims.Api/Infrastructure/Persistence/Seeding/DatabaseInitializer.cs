using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Claims.Api.Infrastructure.Persistence.Seeding;

/// <summary>
/// Development start-up: applies pending migrations, then seeds demo data if the database is empty.
/// Production applies migrations as a separate deployment step and never seeds.
/// </summary>
public sealed partial class DatabaseInitializer(ClaimsDbContext context, ILogger<DatabaseInitializer> logger)
{
    public async Task InitializeAsync(CancellationToken cancellationToken = default)
    {
        await context.Database.MigrateAsync(cancellationToken).ConfigureAwait(false);
        LogMigrated(logger);

        if (await context.Markets.AnyAsync(cancellationToken).ConfigureAwait(false))
        {
            LogAlreadySeeded(logger);
            return;
        }

        var counts = await new DemoDataSeeder(context).SeedAsync(cancellationToken).ConfigureAwait(false);
        LogSeeded(logger, counts);
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Database migrations applied")]
    private static partial void LogMigrated(ILogger logger);

    [LoggerMessage(Level = LogLevel.Information, Message = "Demo data already present; seeding skipped")]
    private static partial void LogAlreadySeeded(ILogger logger);

    [LoggerMessage(Level = LogLevel.Information, Message = "Demo data seeded: {Counts}")]
    private static partial void LogSeeded(ILogger logger, string counts);
}
