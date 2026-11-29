namespace SouqSharm.SharedKernel.Abstractions;

/// <summary>
/// A save lost an optimistic-concurrency race: the row changed (or was already consumed) after it was loaded.
/// Thrown by the unit of work instead of the provider exception; the application decides what the user sees.
/// </summary>
public sealed class ConcurrencyConflictException : Exception
{
    public ConcurrencyConflictException()
        : base("The data was changed by another request.")
    {
    }

    public ConcurrencyConflictException(string message)
        : base(message)
    {
    }

    public ConcurrencyConflictException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}
