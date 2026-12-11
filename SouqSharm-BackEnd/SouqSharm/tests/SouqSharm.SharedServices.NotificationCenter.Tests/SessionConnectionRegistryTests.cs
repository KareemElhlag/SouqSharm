using SouqSharm.SharedKernel.Abstractions;
using SouqSharm.SharedServices.NotificationCenter.Application.Realtime;

namespace SouqSharm.SharedServices.NotificationCenter.Tests;

/// <summary>
/// Cutting live realtime connections on session revoke (ADR-0015), at the registry level: exactly the
/// revoked session's connections abort, the same user's other session is untouched, a connection that
/// races the revoke is refused by the tombstone, and redelivery is a no-op. The real-host proof (real
/// JWT, real hub, real revoke endpoint) is NotificationsSignalRTests in the API integration tests.
/// </summary>
public sealed class SessionConnectionRegistryTests
{
    [Fact]
    public void DisconnectSession_AbortsOnlyThatSessionsConnections()
    {
        var registry = new SessionConnectionRegistry(new FakeClock());
        var revoked = Guid.CreateVersion7();
        var otherSession = Guid.CreateVersion7();
        var aborted = new List<string>();

        Assert.True(registry.TryRegister(revoked, "conn-a1", () => aborted.Add("a1")));
        Assert.True(registry.TryRegister(revoked, "conn-a2", () => aborted.Add("a2")));
        Assert.True(registry.TryRegister(otherSession, "conn-b1", () => aborted.Add("b1")));

        Assert.Equal(2, registry.DisconnectSession(revoked));
        Assert.Equal(["a1", "a2"], aborted.Order());

        // The other session of the same user stays connected and registrable.
        Assert.False(registry.IsRevoked(otherSession));
        Assert.True(registry.TryRegister(otherSession, "conn-b2", () => aborted.Add("b2")));
    }

    [Fact]
    public void DisconnectSession_IsIdempotent_AndUnknownSessionIsANoOp()
    {
        var registry = new SessionConnectionRegistry(new FakeClock());
        var session = Guid.CreateVersion7();
        var aborts = 0;
        Assert.True(registry.TryRegister(session, "conn", () => aborts++));

        Assert.Equal(1, registry.DisconnectSession(session));
        Assert.Equal(0, registry.DisconnectSession(session));
        Assert.Equal(0, registry.DisconnectSession(Guid.CreateVersion7()));
        Assert.Equal(1, aborts);
    }

    [Fact]
    public void ConnectionRacingTheRevoke_IsRefusedByTheTombstone_UntilItExpires()
    {
        var clock = new FakeClock();
        var registry = new SessionConnectionRegistry(clock);
        var session = Guid.CreateVersion7();

        // Revoke lands before the connection registers (it authenticated a moment earlier).
        Assert.Equal(0, registry.DisconnectSession(session));
        Assert.False(registry.TryRegister(session, "late", () => { }));
        Assert.True(registry.IsRevoked(session));

        clock.Advance(SessionConnectionRegistry.RevokedRememberedFor + TimeSpan.FromMinutes(1));
        Assert.False(registry.IsRevoked(session));
    }

    [Fact]
    public void UnregisteredConnection_IsNotAborted_AndAFailingAbortStopsNobody()
    {
        var registry = new SessionConnectionRegistry(new FakeClock());
        var session = Guid.CreateVersion7();
        var aborted = new List<string>();

        Assert.True(registry.TryRegister(session, "gone", () => aborted.Add("gone")));
        Assert.True(registry.TryRegister(session, "broken", () => throw new InvalidOperationException("transport dead")));
        Assert.True(registry.TryRegister(session, "live", () => aborted.Add("live")));
        registry.Unregister(session, "gone");
        registry.Unregister(session, "never-existed");

        Assert.Equal(2, registry.DisconnectSession(session));
        Assert.Equal(["live"], aborted);
    }

    private sealed class FakeClock : IClock
    {
        public DateTimeOffset UtcNow { get; private set; } = new(2026, 12, 11, 0, 0, 0, TimeSpan.Zero);

        public void Advance(TimeSpan by) => UtcNow += by;
    }
}
