using System.Collections.Concurrent;

namespace SouqSharm.SharedServices.Notifications.Development;

/// <summary>
/// Development only: the last messages the "log" senders would have sent (codes included), so developers and
/// tests can read them (GET /_diag/messages). Never registered outside development senders.
/// </summary>
public sealed class DevelopmentMessageLog
{
    private const int Capacity = 200;
    private readonly ConcurrentQueue<SentMessage> _messages = new();

    public IReadOnlyList<SentMessage> All => [.. _messages.Reverse()];

    public IReadOnlyList<SentMessage> For(string recipient) =>
        All.Where(m => string.Equals(m.To, recipient, StringComparison.OrdinalIgnoreCase)).ToList();

    internal void Add(SentMessage message)
    {
        _messages.Enqueue(message);
        while (_messages.Count > Capacity && _messages.TryDequeue(out _))
        {
        }
    }
}

public sealed record SentMessage(string Channel, string To, string? Subject, string Text, DateTimeOffset SentAtUtc);
