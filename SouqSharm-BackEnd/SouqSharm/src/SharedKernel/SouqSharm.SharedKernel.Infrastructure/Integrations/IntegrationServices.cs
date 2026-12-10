using System.Security.Cryptography;
using System.Text;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using SouqSharm.SharedKernel.Abstractions;
using SouqSharm.SharedKernel.Infrastructure.Settings;

namespace SouqSharm.SharedKernel.Infrastructure.Integrations;

/// <summary><see cref="IIntegrationInbox"/> on platform.integration_inbox (unique source + message id).</summary>
public sealed class IntegrationInbox(PlatformSettingsDbContext context, IEnumerable<IInboundIntegrationHandler> handlers, IClock clock) : IIntegrationInbox
{
    public async Task<InboxOutcome> ReceiveAsync(string source, string messageId, string type, string payload, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(source);
        ArgumentException.ThrowIfNullOrWhiteSpace(messageId);
        ArgumentException.ThrowIfNullOrWhiteSpace(type);
        ArgumentNullException.ThrowIfNull(payload);
        var key = source.Trim().ToLowerInvariant();
        if (key.Length > IntegrationInboxEntry.MaxSourceLength || messageId.Length > IntegrationInboxEntry.MaxMessageIdLength
            || type.Length > IntegrationInboxEntry.MaxTypeLength)
        {
            throw new ArgumentException("source, message id or type is too long.");
        }

        if (await context.IntegrationInbox.AnyAsync(e => e.Source == key && e.MessageId == messageId, cancellationToken).ConfigureAwait(false))
        {
            return InboxOutcome.Duplicate;
        }

        var now = clock.UtcNow;
        var entry = new IntegrationInboxEntry(key, messageId, type, Sha256(payload), now);
        context.IntegrationInbox.Add(entry);
        try
        {
            // The unique index decides a race between two deliveries of the same message.
            await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (UniqueConstraintException)
        {
            context.Entry(entry).State = EntityState.Detached;
            return InboxOutcome.Duplicate;
        }

        var handler = handlers.FirstOrDefault(h => string.Equals(h.Source, key, StringComparison.OrdinalIgnoreCase));
        var outcome = InboxOutcome.NoHandler;
        string? error = null;
        if (handler is not null)
        {
            var handled = await handler.HandleAsync(new InboundMessage(key, messageId, type, payload, now), cancellationToken).ConfigureAwait(false);
            outcome = handled.IsSuccess ? InboxOutcome.Processed : InboxOutcome.Failed;
            error = handled.IsSuccess ? null : handled.Error.Code;
        }

        entry.Finish(outcome, error, clock.UtcNow);
        await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return outcome;
    }

    public static string Sha256(string payload) =>
        Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(payload)));
}

/// <summary><see cref="IIntegrationOutbox"/> on platform.integration_outbox.</summary>
public sealed class IntegrationOutbox(PlatformSettingsDbContext context, IClock clock) : IIntegrationOutbox
{
    public async Task<Guid> EnqueueAsync(string target, string type, string payload, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(target);
        ArgumentException.ThrowIfNullOrWhiteSpace(type);
        ArgumentNullException.ThrowIfNull(payload);
        var key = target.Trim().ToLowerInvariant();
        if (key.Length > IntegrationOutboxEntry.MaxTargetLength || type.Length > IntegrationOutboxEntry.MaxTypeLength)
        {
            throw new ArgumentException("target or type is too long.");
        }

        var entry = new IntegrationOutboxEntry(key, type, payload, clock.UtcNow);
        context.IntegrationOutbox.Add(entry);
        await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return entry.Id;
    }
}

/// <summary>
/// Sends due outbox messages to their target's <see cref="IOutboundIntegrationSender"/>. A message whose target has no
/// registered sender is left untouched (v1 registers none, so nothing is ever sent). Never logs payloads.
/// </summary>
public sealed partial class IntegrationOutboxDispatcher(
    PlatformSettingsDbContext context,
    IEnumerable<IOutboundIntegrationSender> senders,
    IClock clock,
    ILogger<IntegrationOutboxDispatcher> logger)
{
    public const int BatchSize = 50;

    /// <summary>Returns how many messages were attempted.</summary>
    public async Task<int> DispatchOnceAsync(CancellationToken cancellationToken = default)
    {
        var byTarget = senders.ToDictionary(s => s.Target.Trim().ToLowerInvariant(), StringComparer.Ordinal);
        if (byTarget.Count == 0)
        {
            return 0;
        }

        var targets = byTarget.Keys.ToList();
        var now = clock.UtcNow;
        var due = await context.IntegrationOutbox
            .Where(e => e.SentAtUtc == null && e.NextAttemptAtUtc != null && e.NextAttemptAtUtc <= now && targets.Contains(e.Target))
            .OrderBy(e => e.NextAttemptAtUtc).ThenBy(e => e.Id)
            .Take(BatchSize)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        foreach (var entry in due)
        {
            var sent = await byTarget[entry.Target]
                .SendAsync(new OutboundMessage(entry.Id, entry.Target, entry.Type, entry.Payload, entry.Attempts + 1), cancellationToken)
                .ConfigureAwait(false);
            if (sent.IsSuccess)
            {
                entry.Sent(clock.UtcNow);
            }
            else
            {
                entry.Failed(sent.Error.Code, clock.UtcNow);
                LogFailed(logger, entry.Id, entry.Target, entry.Attempts, sent.Error.Code);
            }
        }

        await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return due.Count;
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Outbound integration message {MessageId} to {Target} failed (attempt {Attempt}): {Code}.")]
    private static partial void LogFailed(ILogger logger, Guid messageId, string target, int attempt, string code);
}

public static class IntegrationServiceCollectionExtensions
{
    /// <summary>
    /// Inbox, outbox and the dispatcher on schema "platform". Handlers and senders are registered by the integrations
    /// that need them; the host runs the dispatcher on a timer.
    /// </summary>
    public static IServiceCollection AddIntegrationFoundation(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);
        services.AddScoped<IIntegrationInbox, IntegrationInbox>();
        services.AddScoped<IIntegrationOutbox, IntegrationOutbox>();
        services.AddScoped<IntegrationOutboxDispatcher>();
        return services;
    }
}
