namespace SouqSharm.SharedKernel.Abstractions;

/// <summary>
/// Append-only record of security and business events ("who did what, when, from where"). The actor, trace id, IP
/// and user agent are filled in automatically. Changes to entities marked <c>[Audited]</c> are recorded on their own
/// in the same transaction; use this for events that are not an entity change (a failed sign-in, a revoked session).
/// Details must not contain secrets (they are masked anyway).
/// </summary>
public interface IAuditLog
{
    /// <param name="action">Lower-case, dot-separated: "identity.login.failed".</param>
    /// <param name="actorUserId">Who did it, when not the signed-in user (e.g. the account a sign-in was for).</param>
    Task RecordAsync(
        string action,
        string? entityType = null,
        string? entityId = null,
        IReadOnlyDictionary<string, string?>? details = null,
        Guid? actorUserId = null,
        CancellationToken cancellationToken = default);
}

/// <summary>Where the current request comes from (empty outside HTTP, e.g. background jobs).</summary>
public interface IRequestContext
{
    string? IpAddress { get; }

    string? UserAgent { get; }
}
