using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace Claims.Api.Infrastructure.Persistence;

/// <summary>
/// Lets <c>dotnet ef migrations add X --project src/Claims.Api.Infrastructure</c> work without starting the API.
/// Uses ConnectionStrings__Claims if set, otherwise the local Docker Compose database.
/// </summary>
public sealed class ClaimsDbContextFactory : IDesignTimeDbContextFactory<ClaimsDbContext>
{
    public ClaimsDbContext CreateDbContext(string[] args)
    {
        var connectionString = Environment.GetEnvironmentVariable("ConnectionStrings__Claims")
                               ?? ClaimsDbContextOptions.DevelopmentConnectionString;
        var builder = new DbContextOptionsBuilder<ClaimsDbContext>();
        ClaimsDbContextOptions.Configure(builder, connectionString);
        return new ClaimsDbContext(builder.Options);
    }
}
