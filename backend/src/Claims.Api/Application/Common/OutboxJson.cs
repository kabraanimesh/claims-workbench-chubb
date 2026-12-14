using System.Text.Json;
using System.Text.Json.Serialization;

namespace Claims.Api.Application.Common;

/// <summary>How outbox payloads are written and read: camelCase, enums as names.</summary>
public static class OutboxJson
{
    public static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() },
    };
}
