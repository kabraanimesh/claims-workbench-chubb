namespace Claims.Application.Interfaces;

public interface IClock
{
    DateTimeOffset UtcNow { get; }
}
