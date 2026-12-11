namespace SouqSharm.SharedServices.NotificationCenter.Application.Abstractions;

/// <summary>
/// One saved in-app notification, handed to the realtime channel after it is persisted. It carries exactly what
/// the inbox API shows (rendered title/body in the recipient's language, template key as the type, the optional
/// client <c>Data</c> JSON) plus the owner, so the transport can address that user and nobody else. No email,
/// phone or other personal data ever rides this payload.
/// </summary>
public sealed record RealtimeNotification(
    Guid Id,
    Guid UserId,
    string Type,
    string Title,
    string Body,
    string? Data,
    DateTimeOffset CreatedAtUtc,
    DateTimeOffset? ReadAtUtc);

/// <summary>
/// Best-effort instant delivery of an already-saved notification (SignalR in the host). The database inbox is
/// the source of truth: a client that is offline, or a push that fails, loses nothing — it reads what it missed
/// from the notifications API after reconnecting. Implementations must not throw for a delivery failure, and
/// the caller treats a throw the same way: the saved notification and any queued email stand.
/// </summary>
public interface IRealtimeNotificationPusher
{
    Task PushAsync(RealtimeNotification notification, CancellationToken cancellationToken = default);
}

/// <summary>No realtime transport (tests, tools): notifications are still saved and emailed as usual.</summary>
public sealed class NullRealtimeNotificationPusher : IRealtimeNotificationPusher
{
    public Task PushAsync(RealtimeNotification notification, CancellationToken cancellationToken = default) =>
        Task.CompletedTask;
}
