using Claims.Application;
using Claims.Infrastructure;
using Claims.Worker;

// Composition root for the separately scaled worker process (ADR 0001).
var builder = Host.CreateApplicationBuilder(args);

builder.Services.AddApplication();
builder.Services.AddInfrastructure(builder.Configuration);
builder.Services.AddHostedService<OutboxDispatcher>();

var host = builder.Build();
host.Run();
