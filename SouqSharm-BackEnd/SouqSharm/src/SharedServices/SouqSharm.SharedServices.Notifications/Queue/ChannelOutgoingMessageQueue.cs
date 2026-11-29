using System.Threading.Channels;
using SouqSharm.SharedServices.Contracts.Notifications;

namespace SouqSharm.SharedServices.Notifications.Queue;

/// <summary>In-memory bounded queue read by <see cref="OutgoingMessageDispatcher"/>.</summary>
internal sealed class ChannelOutgoingMessageQueue : IOutgoingMessageQueue
{
    private readonly Channel<OutgoingMessage> _channel = Channel.CreateBounded<OutgoingMessage>(
        new BoundedChannelOptions(10_000) { FullMode = BoundedChannelFullMode.Wait, SingleReader = true });

    public ChannelReader<OutgoingMessage> Reader => _channel.Reader;

    public ValueTask QueueEmailAsync(EmailMessage message, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(message);
        return _channel.Writer.WriteAsync(new OutgoingMessage(message, null), cancellationToken);
    }

    public ValueTask QueueSmsAsync(SmsMessage message, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(message);
        return _channel.Writer.WriteAsync(new OutgoingMessage(null, message), cancellationToken);
    }
}

internal sealed record OutgoingMessage(EmailMessage? Email, SmsMessage? Sms);
