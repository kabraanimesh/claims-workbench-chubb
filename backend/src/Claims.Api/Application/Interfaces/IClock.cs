namespace Claims.Api.Application.Interfaces;

public interface IClock
{
    DateTimeOffset UtcNow { get; }
}
