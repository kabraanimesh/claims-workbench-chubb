using Claims.Api.Application.Interfaces;

namespace Claims.Api.Infrastructure.Common;

internal sealed class SystemClock : IClock
{
    public DateTimeOffset UtcNow => DateTimeOffset.UtcNow;
}
