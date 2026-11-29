namespace SouqSharm.SharedServices.Contracts.Notifications;

/// <summary>
/// Hand a message to the background sender and return at once: the request never waits for (or fails because of)
/// an email/SMS provider, and every request takes the same time whether a message is sent or not.
/// Delivery is retried a few times; it is not durable across restarts (a user can ask for a new code).
/// </summary>
public interface IOutgoingMessageQueue
{
    ValueTask QueueEmailAsync(EmailMessage message, CancellationToken cancellationToken = default);

    ValueTask QueueSmsAsync(SmsMessage message, CancellationToken cancellationToken = default);
}
