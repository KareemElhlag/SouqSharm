namespace SouqSharm.SharedKernel.Abstractions;

/// <summary>
/// A row lock or advisory lock was not granted within its timeout (another request holds it). Thrown by the unit of work
/// instead of the provider exception; mapped to GEN.Busy (503). Never retried automatically.
/// </summary>
public sealed class LockTimeoutException : Exception
{
    public LockTimeoutException()
        : base("The data is locked by another request.")
    {
    }

    public LockTimeoutException(string message)
        : base(message)
    {
    }

    public LockTimeoutException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}
