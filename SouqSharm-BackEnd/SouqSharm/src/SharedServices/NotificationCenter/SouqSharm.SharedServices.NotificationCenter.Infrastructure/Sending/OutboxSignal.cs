using System.Threading.Channels;
using SouqSharm.SharedServices.NotificationCenter.Application.Abstractions;

namespace SouqSharm.SharedServices.NotificationCenter.Infrastructure.Sending;

/// <summary>A doorbell: many rings while the dispatcher is busy count as one.</summary>
internal sealed class OutboxSignal : IOutboxSignal
{
    private readonly Channel<bool> _bell = Channel.CreateBounded<bool>(new BoundedChannelOptions(1) { FullMode = BoundedChannelFullMode.DropWrite });

    public void Notify() => _bell.Writer.TryWrite(true);

    /// <summary>Returns when rung or after <paramref name="timeout"/>.</summary>
    public async Task WaitAsync(TimeSpan timeout, CancellationToken cancellationToken)
    {
        using var wait = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        wait.CancelAfter(timeout);
        try
        {
            await _bell.Reader.ReadAsync(wait.Token).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            // Timed out: poll anyway (retries become due without anyone ringing).
        }
    }
}
