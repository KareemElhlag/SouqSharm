using SouqSharm.SharedKernel.Domain;

namespace SouqSharm.SharedServices.NotificationCenter.Domain.Outbox;

/// <summary>
/// A message waiting to leave through a provider, stored in the same database as the data that caused it, so it
/// survives restarts. It is also the delivery record: status, attempts, provider, last error, times.
/// Secrets (one-time codes) are wiped from <see cref="Payload"/> as soon as the message reaches a final state.
/// </summary>
public sealed class OutboxMessage : AggregateRoot<Guid>
{
    public const int MaxRecipientLength = 256;
    public const int MaxErrorLength = 500;
    public const string WipedPayload = "{}";

    private OutboxMessage(
        Guid id,
        DeliveryChannel channel,
        string recipient,
        string payload,
        bool containsSecret,
        string? templateKey,
        DateTimeOffset createdAtUtc,
        DateTimeOffset? expiresAtUtc)
        : base(id)
    {
        Channel = channel;
        Recipient = recipient;
        Payload = payload;
        ContainsSecret = containsSecret;
        TemplateKey = templateKey;
        CreatedAtUtc = createdAtUtc;
        NextAttemptAtUtc = createdAtUtc;
        ExpiresAtUtc = expiresAtUtc;
        Status = OutboxStatus.Pending;
    }

    private OutboxMessage()
    {
        Recipient = null!;
        Payload = null!;
    }

    public DeliveryChannel Channel { get; private set; }

    /// <summary>Email address or E.164 phone number.</summary>
    public string Recipient { get; private set; }

    /// <summary>The serialized message (JSON). <see cref="WipedPayload"/> once a secret message is final.</summary>
    public string Payload { get; private set; }

    public bool ContainsSecret { get; private set; }

    /// <summary>The template it came from, or null for ready-made messages (one-time codes).</summary>
    public string? TemplateKey { get; private set; }

    public OutboxStatus Status { get; private set; }

    public int Attempts { get; private set; }

    public DateTimeOffset CreatedAtUtc { get; private set; }

    public DateTimeOffset NextAttemptAtUtc { get; private set; }

    public DateTimeOffset? ExpiresAtUtc { get; private set; }

    /// <summary>When it reached a final state.</summary>
    public DateTimeOffset? CompletedAtUtc { get; private set; }

    /// <summary>The provider that handled the last attempt (e.g. "smtp").</summary>
    public string? Provider { get; private set; }

    public string? LastError { get; private set; }

    public bool IsFinal => Status != OutboxStatus.Pending;

    public static OutboxMessage Create(
        DeliveryChannel channel,
        string recipient,
        string payload,
        DateTimeOffset now,
        DateTimeOffset? expiresAtUtc = null,
        bool containsSecret = false,
        string? templateKey = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(recipient);
        ArgumentException.ThrowIfNullOrWhiteSpace(payload);
        if (recipient.Length > MaxRecipientLength)
        {
            throw new ArgumentException($"Recipient is longer than {MaxRecipientLength} characters.", nameof(recipient));
        }

        return new OutboxMessage(Guid.CreateVersion7(now), channel, recipient, payload, containsSecret, templateKey, now, expiresAtUtc);
    }

    /// <summary>Pending and its next attempt time has come.</summary>
    public bool IsDue(DateTimeOffset now) => Status == OutboxStatus.Pending && NextAttemptAtUtc <= now;

    public bool IsExpired(DateTimeOffset now) => ExpiresAtUtc is not null && ExpiresAtUtc <= now;

    public void MarkSent(string provider, DateTimeOffset now)
    {
        EnsurePending();
        Attempts++;
        Provider = provider;
        LastError = null;
        Complete(OutboxStatus.Sent, now);
    }

    /// <summary>
    /// Records a failed attempt. Another attempt is scheduled after <paramref name="retryDelays"/>[attempt-1]; after
    /// <paramref name="maxAttempts"/> the message is dead.
    /// </summary>
    public void MarkFailed(string? provider, string error, DateTimeOffset now, int maxAttempts, IReadOnlyList<TimeSpan> retryDelays)
    {
        ArgumentNullException.ThrowIfNull(retryDelays);
        EnsurePending();
        Attempts++;
        Provider = provider;
        LastError = string.IsNullOrWhiteSpace(error) ? "unknown" : (error.Length <= MaxErrorLength ? error : error[..MaxErrorLength]);
        if (Attempts >= maxAttempts || retryDelays.Count == 0)
        {
            Complete(OutboxStatus.Dead, now);
            return;
        }

        NextAttemptAtUtc = now + retryDelays[Math.Min(Attempts - 1, retryDelays.Count - 1)];
    }

    /// <summary>Too late to be useful (e.g. the code inside expired): never sent.</summary>
    public void Expire(DateTimeOffset now)
    {
        EnsurePending();
        Complete(OutboxStatus.Expired, now);
    }

    private void Complete(OutboxStatus status, DateTimeOffset now)
    {
        Status = status;
        CompletedAtUtc = now;
        if (ContainsSecret)
        {
            Payload = WipedPayload;
        }
    }

    private void EnsurePending()
    {
        if (Status != OutboxStatus.Pending)
        {
            throw new InvalidOperationException($"Outbox message {Id} is already {Status}.");
        }
    }
}
