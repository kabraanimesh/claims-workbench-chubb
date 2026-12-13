namespace Claims.Api.Application.Interfaces;

/// <summary>
/// Queues an integration event in the transactional outbox. Nothing is sent until the unit of work commits,
/// and then only by the worker (ADR 0006).
/// </summary>
public interface IOutbox
{
    void Enqueue<TEvent>(TEvent integrationEvent) where TEvent : notnull;
}
