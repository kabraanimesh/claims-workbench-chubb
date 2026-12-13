namespace Claims.Api.Application.Common;

/// <summary>Raised by <see cref="Interfaces.IUnitOfWork"/> when an optimistic concurrency check fails on save.</summary>
public sealed class ConcurrencyConflictException : Exception
{
    public ConcurrencyConflictException() : base("The record was modified by another user.") { }
    public ConcurrencyConflictException(string message) : base(message) { }
    public ConcurrencyConflictException(string message, Exception inner) : base(message, inner) { }
}
