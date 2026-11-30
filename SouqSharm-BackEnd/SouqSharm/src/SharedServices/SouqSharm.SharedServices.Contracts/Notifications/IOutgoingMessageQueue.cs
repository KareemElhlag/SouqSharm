namespace SouqSharm.SharedServices.Contracts.Notifications;

/// <summary>
/// Hand a ready-made message (e.g. a one-time code) to the durable outbox and return at once: the request never waits
/// for (or fails because of) an email/SMS provider. Delivery survives restarts and is retried with back-off; every
/// attempt is recorded (status, attempts, provider, last error). For template-based notifications use
/// <see cref="INotificationService"/> instead.
/// </summary>
public interface IOutgoingMessageQueue
{
    ValueTask QueueEmailAsync(EmailMessage message, CancellationToken cancellationToken = default) =>
        QueueEmailAsync(message, OutgoingMessageOptions.Default, cancellationToken);

    ValueTask QueueEmailAsync(EmailMessage message, OutgoingMessageOptions options, CancellationToken cancellationToken = default);

    ValueTask QueueSmsAsync(SmsMessage message, CancellationToken cancellationToken = default) =>
        QueueSmsAsync(message, OutgoingMessageOptions.Default, cancellationToken);

    ValueTask QueueSmsAsync(SmsMessage message, OutgoingMessageOptions options, CancellationToken cancellationToken = default);
}

/// <param name="ExpiresAtUtc">After this time the message is not sent any more (e.g. a code that expired).</param>
/// <param name="ContainsSecret">The content (e.g. a one-time code) is wiped from the outbox once sent, expired or given up.</param>
public sealed record OutgoingMessageOptions(DateTimeOffset? ExpiresAtUtc = null, bool ContainsSecret = false)
{
    public static readonly OutgoingMessageOptions Default = new();
}
