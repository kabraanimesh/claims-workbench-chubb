using Claims.Api.Application.Common;
using Claims.Api.Application.Dtos.Claims;
using Claims.Api.Application.Interfaces;
using Claims.Api.Application.Mapping;
using Claims.Api.Application.Security;

namespace Claims.Api.Application.Services.Claims;

public interface ITimelineService
{
    Task<Result<TimelinePageDto>> GetAsync(Guid claimId, string? cursor, int? limit, CancellationToken cancellationToken);
}

/// <summary>The claim's activity feed is a read model over the append-only audit log (DESIGN §5).</summary>
internal sealed class TimelineService(IClaimRepository claims, ITimelineQueries timeline, IRequestContext caller) : ITimelineService
{
    private const int DefaultLimit = 50;
    private const int MaxLimit = 100;

    public async Task<Result<TimelinePageDto>> GetAsync(Guid claimId, string? cursor, int? limit, CancellationToken cancellationToken)
    {
        var access = await claims.GetAccessInfoAsync(claimId, cancellationToken).ConfigureAwait(false);
        if (access is null || !ClaimAccess.CanRead(caller, access)) return Error.NotFound("Claim", claimId);
        if (!TimelineMapping.TryDecodeCursor(cursor, out var before))
        {
            return Error.Validation("timeline.cursor_invalid", "The cursor is not valid.",
                new Dictionary<string, string[]> { ["cursor"] = ["Use the nextCursor value from the previous page."] });
        }

        var take = Math.Clamp(limit ?? DefaultLimit, 1, MaxLimit);
        var rows = await timeline.GetAsync(claimId, before, take + 1, cancellationToken).ConfigureAwait(false);
        var items = rows.Take(take).Select(TimelineMapping.ToDto).ToList();
        var next = rows.Count > take ? TimelineMapping.EncodeCursor(items[^1]) : null;
        return new TimelinePageDto(items, next);
    }
}
