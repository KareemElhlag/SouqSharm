using SouqSharm.SharedKernel.Abstractions;

namespace SouqSharm.SharedServices.NotificationCenter.Application.Realtime;

/// <summary>
/// This instance's live hub connections, grouped by the session id (<c>sid</c> claim) they authenticated
/// with, each with the delegate that aborts it. Revoking a session aborts exactly its connections; the
/// same user's other sessions are untouched. A revoked session is also remembered for
/// <see cref="RevokedRememberedFor"/> (a tombstone): a connection that authenticated a moment before the
/// revoke — or on an instance whose session-validator cache had not caught up — registers after the abort
/// sweep and is refused here instead of surviving it. Session ids are never reused, so the tombstone can
/// only refuse the revoked session itself. Pure in-memory state, no transport types: the hub supplies the
/// abort delegate, and cross-instance fan-out lives in the Api layer (Redis pub/sub when configured).
/// </summary>
public sealed class SessionConnectionRegistry(IClock clock)
{
    /// <summary>How long a revoked session id is refused at connect time. Covers the outbox delivery delay
    /// plus the session-validator cache window on other instances, with wide margin.</summary>
    public static readonly TimeSpan RevokedRememberedFor = TimeSpan.FromHours(1);

    private readonly Lock _gate = new();
    private readonly Dictionary<Guid, Dictionary<string, Action>> _connectionsBySession = [];
    private readonly Dictionary<Guid, DateTimeOffset> _revokedAt = [];

    /// <summary>
    /// Tracks one live connection. Returns false when the session is already revoked (tombstoned): the
    /// caller must abort the connection instead of letting it receive pushes.
    /// </summary>
    public bool TryRegister(Guid sessionId, string connectionId, Action abort)
    {
        ArgumentException.ThrowIfNullOrEmpty(connectionId);
        ArgumentNullException.ThrowIfNull(abort);

        lock (_gate)
        {
            if (IsRevokedLocked(sessionId))
            {
                return false;
            }

            if (!_connectionsBySession.TryGetValue(sessionId, out var connections))
            {
                connections = [];
                _connectionsBySession[sessionId] = connections;
            }

            connections[connectionId] = abort;
            return true;
        }
    }

    /// <summary>Forgets one connection (it closed, however it closed). Unknown ids are a no-op.</summary>
    public void Unregister(Guid sessionId, string connectionId)
    {
        lock (_gate)
        {
            if (_connectionsBySession.TryGetValue(sessionId, out var connections)
                && connections.Remove(connectionId)
                && connections.Count == 0)
            {
                _connectionsBySession.Remove(sessionId);
            }
        }
    }

    /// <summary>
    /// Tombstones the session and aborts every local connection opened with it. Returns how many were
    /// aborted. Idempotent: a second call aborts nothing (the tombstone is refreshed). One connection's
    /// abort failing never stops the others.
    /// </summary>
    public int DisconnectSession(Guid sessionId)
    {
        List<Action> aborts;
        lock (_gate)
        {
            _revokedAt[sessionId] = clock.UtcNow;
            PruneRevokedLocked();
            aborts = _connectionsBySession.Remove(sessionId, out var connections)
                ? [.. connections.Values]
                : [];
        }

        foreach (var abort in aborts)
        {
            try
            {
                abort();
            }
            catch (Exception)
            {
                // The transport is already gone; cutting the remaining connections matters more.
            }
        }

        return aborts.Count;
    }

    /// <summary>Is this session tombstoned as revoked (within <see cref="RevokedRememberedFor"/>)?</summary>
    public bool IsRevoked(Guid sessionId)
    {
        lock (_gate)
        {
            return IsRevokedLocked(sessionId);
        }
    }

    private bool IsRevokedLocked(Guid sessionId)
    {
        if (!_revokedAt.TryGetValue(sessionId, out var revokedAt))
        {
            return false;
        }

        if (clock.UtcNow - revokedAt < RevokedRememberedFor)
        {
            return true;
        }

        _revokedAt.Remove(sessionId);
        return false;
    }

    // Tombstones are one small entry per revoked session; sweep the expired ones only once the map is
    // large enough to matter, so a mass revoke stays linear.
    private void PruneRevokedLocked()
    {
        if (_revokedAt.Count <= 512)
        {
            return;
        }

        var cutoff = clock.UtcNow - RevokedRememberedFor;
        foreach (var sessionId in _revokedAt.Where(pair => pair.Value <= cutoff).Select(pair => pair.Key).ToList())
        {
            _revokedAt.Remove(sessionId);
        }
    }
}
