using Claims.Application;
using Claims.Infrastructure;
using Claims.Infrastructure.Persistence.Seeding;

// Composition root: the only Api file allowed to reference Claims.Infrastructure (ADR 0013).
var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllers();
builder.Services.AddOpenApi();
builder.Services.AddProblemDetails();

builder.Services.AddApplication();
builder.Services.AddInfrastructure(builder.Configuration);

var app = builder.Build();

// Development only: apply migrations and seed demo data. Production runs migrations as a deployment step.
// The worker never migrates, so two processes can't race on schema changes.
if (app.Configuration.GetValue<bool>("Database:MigrateAndSeedOnStartup"))
{
    await using var scope = app.Services.CreateAsyncScope();
    await scope.ServiceProvider.GetRequiredService<DatabaseInitializer>().InitializeAsync();
}

app.UseExceptionHandler();
app.UseStatusCodePages();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

app.UseAuthorization();
app.MapControllers();

await app.RunAsync();

// Exposed for WebApplicationFactory in integration tests.
public partial class Program;
