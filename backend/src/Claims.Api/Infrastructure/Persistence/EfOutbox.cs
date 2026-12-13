using System.Text.Json;
using System.Text.Json.Serialization;
using Claims.Api.Application.Interfaces;
using Claims.Models.Entities;

namespace Claims.Api.Infrastructure.Persistence;

/// <summary>Adds outbox rows to the current unit of work; they commit (or roll back) with the business change.</summary>
internal sealed class EfOutbox(ClaimsDbContext context, IClock clock, IRequestContext requestContext) : IOutbox
{
    internal static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() },
    };

    public void Enqueue<TEvent>(TEvent integrationEvent) where TEvent : notnull
    {
        var now = clock.UtcNow;
        context.OutboxMessages.Add(new OutboxMessage
        {
            Type = typeof(TEvent).Name,
            Payload = JsonSerializer.Serialize(integrationEvent, JsonOptions),
            OccurredAt = now,
            AvailableAt = now,
            CorrelationId = requestContext.CorrelationId,
        });
    }
}
