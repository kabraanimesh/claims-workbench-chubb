using System.Globalization;
using System.Text;
using System.Text.Json;
using Claims.Api.Application.Dtos.Claims;
using Claims.Api.Application.Interfaces;

namespace Claims.Api.Application.Mapping;

/// <summary>Turns raw audit rows into timeline entries with a one-line, human-readable summary.</summary>
internal static class TimelineMapping
{
    public static TimelineEntryDto ToDto(TimelineRow row)
    {
        var before = Parse(row.Before);
        var after = Parse(row.After);
        var actor = new TimelineActorDto(row.ActorId, row.ActorName ?? (row.ActorId is null ? "System" : "Unknown user"), row.ActorRole ?? "System");
        return new TimelineEntryDto(row.Id, row.OccurredAt, row.Action, Summarise(row.Action, before, after), row.EntityType,
            row.EntityId, actor, row.Reason, before, after);
    }

    public static string EncodeCursor(TimelineEntryDto last) =>
        string.Create(CultureInfo.InvariantCulture, $"{last.OccurredAt.UtcTicks}-{last.Id}");

    public static bool TryDecodeCursor(string? cursor, out TimelineCursor? decoded)
    {
        decoded = null;
        if (string.IsNullOrEmpty(cursor)) return true;
        var parts = cursor.Split('-');
        if (parts.Length != 2
            || !long.TryParse(parts[0], NumberStyles.None, CultureInfo.InvariantCulture, out var ticks)
            || !long.TryParse(parts[1], NumberStyles.None, CultureInfo.InvariantCulture, out var id)
            || ticks > DateTimeOffset.MaxValue.UtcTicks)
        {
            return false;
        }
        decoded = new TimelineCursor(new DateTimeOffset(ticks, TimeSpan.Zero), id);
        return true;
    }

    private static string Summarise(string action, JsonElement? before, JsonElement? after) => action switch
    {
        "ClaimRegistered" => "Claim registered",
        "ClaimStatusChanged" => $"Status changed from {Humanize(Get(before, "Status"))} to {Humanize(Get(after, "Status"))}",
        "ReserveSet" => $"{Humanize(Get(after, "Category"))} reserve set to {Get(after, "ResultingAmount")}",
        "ReserveChangeRequested" => $"{Humanize(Get(after, "Category"))} reserve change to {Get(after, "ResultingAmount")} sent for approval",
        "ReserveApproved" => "Reserve change approved",
        "ReserveRejected" => "Reserve change rejected",
        "PaymentRecorded" => $"Payment of {Get(after, "Amount")} to {Get(after, "Payee")}",
        "RepairerAssigned" when Get(after, "Status") == "Cancelled" => "Previous repairer assignment cancelled",
        "RepairerAssigned" => $"Repairer assigned: {Get(after, "RepairerName")}",
        "RepairerMessageAttemptFailed" => $"Message delivery attempt {Get(after, "AttemptCount")} failed, retrying",
        "RepairerMessageRetried" => "Failed message queued again",
        "RepairerMessageQueued" => $"Message to repairer queued: {Get(after, "Subject")}",
        "RepairerMessageDelivered" => "Message delivered to repairer",
        "RepairerMessageFailed" => "Message delivery failed",
        "RepairerMessageReceived" => $"Reply from repairer: {Get(after, "Subject")}",
        "DocumentUploaded" => $"Document uploaded: {Get(after, "FileName")}",
        "NoteAdded" => "Note added",
        _ => Humanize(action),
    };

    private static JsonElement? Parse(string? json)
    {
        if (string.IsNullOrEmpty(json)) return null;
        using var document = JsonDocument.Parse(json);
        return document.RootElement.Clone();
    }

    private static string Get(JsonElement? element, string property) =>
        element is { ValueKind: JsonValueKind.Object } e && e.TryGetProperty(property, out var value)
            ? value.ValueKind == JsonValueKind.String ? value.GetString() ?? "" : value.ToString()
            : "?";

    /// <summary>"AwaitingInfo" → "Awaiting info".</summary>
    internal static string Humanize(string value)
    {
        var builder = new StringBuilder(value.Length + 4);
        for (var i = 0; i < value.Length; i++)
        {
            var c = value[i];
            if (i > 0 && char.IsUpper(c) && !char.IsUpper(value[i - 1]))
            {
                builder.Append(' ').Append(char.ToLowerInvariant(c));
            }
            else
            {
                builder.Append(c);
            }
        }
        return builder.ToString();
    }
}
