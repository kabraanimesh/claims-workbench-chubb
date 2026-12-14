namespace Claims.Api.Application.Interfaces;

/// <summary>What the dispatcher does with the outbox row after a handler ran.</summary>
public sealed record OutboxOutcome(DateTimeOffset? RetryAt)
{
    public static readonly OutboxOutcome Done = new((DateTimeOffset?)null);

    public static OutboxOutcome Retry(DateTimeOffset at) => new(at);
}

/// <summary>
/// Handles one type of outbox event in the worker. Delivery is at least once, so a handler must cope with seeing the
/// same event again (check state first). Throwing means "try again later"; the dispatcher backs off and gives up
/// after a few tries.
/// </summary>
public interface IOutboxHandler
{
    /// <summary>The event record's name, as written to <c>outbox_messages.type</c>.</summary>
    string EventType { get; }

    Task<OutboxOutcome> HandleAsync(string payload, CancellationToken cancellationToken);
}
