using System.Text.Json;

namespace Claims.Api.Application.Dtos.Claims;

public sealed record TimelineActorDto(Guid? Id, string Name, string Role);

/// <summary>One audit-log entry, newest first. <c>Before</c>/<c>After</c> hold the changed fields only.</summary>
public sealed record TimelineEntryDto(
    long Id,
    DateTimeOffset OccurredAt,
    string Action,
    string Summary,
    string EntityType,
    string EntityId,
    TimelineActorDto Actor,
    string? Reason,
    JsonElement? Before,
    JsonElement? After);

/// <summary>Pass <c>NextCursor</c> back as <c>cursor</c> to get older entries; null when there are none.</summary>
public sealed record TimelinePageDto(IReadOnlyList<TimelineEntryDto> Items, string? NextCursor);
