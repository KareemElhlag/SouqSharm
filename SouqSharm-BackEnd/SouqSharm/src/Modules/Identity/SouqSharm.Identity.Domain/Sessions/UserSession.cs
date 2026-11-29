using SouqSharm.Identity.Domain.Users;
using SouqSharm.SharedKernel.Domain;

namespace SouqSharm.Identity.Domain.Sessions;

/// <summary>
/// One signed-in device. Access tokens carry its id (sid) and stop working the moment it is revoked;
/// refresh tokens belong to it and rotate on every use. It never outlives <see cref="ExpiresAtUtc"/>
/// (absolute limit), however often it is refreshed.
/// </summary>
public sealed class UserSession : AggregateRoot<SessionId>
{
    public const int MaxDeviceNameLength = 100;
    public const int MaxUserAgentLength = 300;
    public const int MaxIpAddressLength = 45;

    private UserSession(
        SessionId id,
        UserId userId,
        ClientType clientType,
        Guid securityStamp,
        DateTimeOffset now,
        DateTimeOffset expiresAt)
        : base(id)
    {
        UserId = userId;
        ClientType = clientType;
        SecurityStamp = securityStamp;
        AuthenticatedAtUtc = now;
        LastSeenAtUtc = now;
        ExpiresAtUtc = expiresAt;
    }

    private UserSession()
    {
    }

    public UserId UserId { get; private set; }

    public ClientType ClientType { get; private set; }

    public string? DeviceName { get; private set; }

    public string? UserAgent { get; private set; }

    public string? IpAddress { get; private set; }

    /// <summary>The user's security stamp at sign-in: a password change makes every older session invalid.</summary>
    public Guid SecurityStamp { get; private set; }

    /// <summary>When the password was typed (the access token's auth_time).</summary>
    public DateTimeOffset AuthenticatedAtUtc { get; private set; }

    public DateTimeOffset LastSeenAtUtc { get; private set; }

    /// <summary>Absolute end: no refresh can extend the session beyond this.</summary>
    public DateTimeOffset ExpiresAtUtc { get; private set; }

    public DateTimeOffset? RevokedAtUtc { get; private set; }

    public SessionRevokeReason? RevokeReason { get; private set; }

    public static UserSession Start(
        User user,
        ClientType clientType,
        ClientDevice device,
        DateTimeOffset now,
        TimeSpan maxLifetime)
    {
        ArgumentNullException.ThrowIfNull(user);
        ArgumentNullException.ThrowIfNull(device);

        var session = new UserSession(SessionId.New(), user.Id, clientType, user.SecurityStamp, now, now + maxLifetime);
        session.Apply(device);
        session.DeviceName = Clip(device.DeviceName, MaxDeviceNameLength);
        session.Raise(new SessionStarted(session.Id, user.Id, clientType, now));
        return session;
    }

    public bool IsActive(DateTimeOffset now) => RevokedAtUtc is null && now < ExpiresAtUtc;

    /// <summary>Still valid for this user: active and started after the last password change.</summary>
    public bool IsValidFor(User user, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(user);
        return IsActive(now) && user.Id == UserId && user.SecurityStamp == SecurityStamp;
    }

    /// <summary>
    /// After the user changed the password from this very session: this device stays signed in with the new stamp,
    /// every other session (old stamp) ends at its next refresh.
    /// </summary>
    public void AdoptSecurityStamp(User user)
    {
        ArgumentNullException.ThrowIfNull(user);
        if (user.Id == UserId)
        {
            SecurityStamp = user.SecurityStamp;
        }
    }

    /// <summary>Refresh: remember where the device is now.</summary>
    public void Touch(ClientDevice device, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(device);
        Apply(device);
        LastSeenAtUtc = now;
    }

    /// <summary>Idempotent: the first reason is kept.</summary>
    public void Revoke(SessionRevokeReason reason, DateTimeOffset now)
    {
        if (RevokedAtUtc is not null)
        {
            return;
        }

        RevokedAtUtc = now;
        RevokeReason = reason;
        Raise(new SessionRevoked(Id, UserId, reason, now));
    }

    private void Apply(ClientDevice device)
    {
        UserAgent = Clip(device.UserAgent, MaxUserAgentLength) ?? UserAgent;
        IpAddress = Clip(device.IpAddress, MaxIpAddressLength) ?? IpAddress;
    }

    private static string? Clip(string? value, int max)
    {
        var trimmed = value?.Trim();
        if (string.IsNullOrEmpty(trimmed))
        {
            return null;
        }

        return trimmed.Length <= max ? trimmed : trimmed[..max];
    }
}

/// <summary>What the server knows about the calling device (from the request, never from the body except the name).</summary>
public sealed record ClientDevice(string? IpAddress, string? UserAgent, string? DeviceName = null);

public sealed record SessionStarted(SessionId SessionId, UserId UserId, ClientType ClientType, DateTimeOffset OccurredOn) : DomainEvent(OccurredOn);

public sealed record SessionRevoked(SessionId SessionId, UserId UserId, SessionRevokeReason Reason, DateTimeOffset OccurredOn) : DomainEvent(OccurredOn);
