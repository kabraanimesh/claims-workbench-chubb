using Claims.Api.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Claims.Api.IntegrationTests.Persistence;

public class ModelSnapshotTests
{
    [Fact]
    public void Entities_and_migrations_are_in_sync()
    {
        // Compares the model built from Claims.Models + configurations with the latest migration snapshot.
        // Fails if someone changed an entity without running `dotnet ef migrations add`. No database needed.
        using var context = new ClaimsDbContextFactory().CreateDbContext([]);

        Assert.False(context.Database.HasPendingModelChanges(),
            "Entity model has changes not captured in a migration. Run: dotnet ef migrations add <Name> --project src/Claims.Api.Infrastructure");
    }
}
