namespace SouqSharm.SharedKernel.Results;

/// <summary>
/// Error category as declared in the error catalog ("type" field).
/// Code never sets it: Hosting reads it from the catalog and maps it to HTTP.
/// </summary>
public enum ErrorType
{
    Failure = 0,
    Validation = 1,
    NotFound = 2,
    Conflict = 3,
    Unauthorized = 4,
    Forbidden = 5,
    TooManyRequests = 6,

    /// <summary>Temporarily unavailable (e.g. a lock is held): retry shortly (503).</summary>
    Unavailable = 7,
}
