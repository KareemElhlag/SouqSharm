using System.Text.Json;
using SouqSharm.SharedKernel.Abstractions;
using SouqSharm.SharedServices.Contracts.Notifications;
using SouqSharm.SharedServices.NotificationCenter.Application.Abstractions;
using SouqSharm.SharedServices.NotificationCenter.Domain.Outbox;

namespace SouqSharm.SharedServices.NotificationCenter.Application.Sending;

/// <summary>Ready-made messages (one-time codes) into the durable outbox; the dispatcher sends them.</summary>
public sealed class OutboxMessageQueue(
    IOutboxRepository outbox,
    INotificationCenterUnitOfWork unitOfWork,
    IOutboxSignal signal,
    IClock clock) : IOutgoingMessageQueue
{
    public ValueTask QueueEmailAsync(EmailMessage message, OutgoingMessageOptions options, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(message);
        return AddAsync(DeliveryChannel.Email, message.To, JsonSerializer.Serialize(message), options, cancellationToken);
    }

    public ValueTask QueueSmsAsync(SmsMessage message, OutgoingMessageOptions options, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(message);
        return AddAsync(DeliveryChannel.Sms, message.To, JsonSerializer.Serialize(message), options, cancellationToken);
    }

    private async ValueTask AddAsync(DeliveryChannel channel, string recipient, string payload, OutgoingMessageOptions options, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(options);
        outbox.Add(OutboxMessage.Create(channel, recipient, payload, clock.UtcNow, options.ExpiresAtUtc, options.ContainsSecret));
        await unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        signal.Notify();
    }
}
