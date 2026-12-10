using SouqSharm.SharedKernel.Abstractions;

namespace SouqSharm.SharedKernel.Infrastructure.Integrations;

/// <summary>platform.integration_inbox: one row per (source, message id); the payload is stored only as a hash.</summary>
public sealed class IntegrationInboxEntry
{
    public const int MaxSourceLength = 50;
    public const int MaxMessageIdLength = 200;
    public const int MaxTypeLength = 100;
    public const int MaxErrorLength = 500;

    public IntegrationInboxEntry(string source, string messageId, string type, string payloadSha256, DateTimeOffset now)
    {
        Id = Guid.CreateVersion7(now);
        Source = source;
        MessageId = messageId;
        Type = type;
        PayloadSha256 = payloadSha256;
        ReceivedAtUtc = now;
    }

    /// <summary>Required by EF Core.</summary>
    private IntegrationInboxEntry()
    {
        Source = MessageId = Type = PayloadSha256 = string.Empty;
    }

    public Guid Id { get; private set; }

    public string Source { get; private set; }

    public string MessageId { get; private set; }

    public string Type { get; private set; }

    public string PayloadSha256 { get; private set; }

    public DateTimeOffset ReceivedAtUtc { get; private set; }

    public DateTimeOffset? ProcessedAtUtc { get; private set; }

    public InboxOutcome? Outcome { get; private set; }

    public string? Error { get; private set; }

    public void Finish(InboxOutcome outcome, string? error, DateTimeOffset now)
    {
        Outcome = outcome;
        Error = error is { Length: > MaxErrorLength } ? error[..MaxErrorLength] : error;
        ProcessedAtUtc = now;
    }
}

/// <summary>platform.integration_outbox: a message to send, with its attempts and the next try time.</summary>
public sealed class IntegrationOutboxEntry
{
    public const int MaxTargetLength = 50;
    public const int MaxTypeLength = 100;
    public const int MaxErrorLength = 500;
    public const int MaxAttempts = 10;

    public IntegrationOutboxEntry(string target, string type, string payload, DateTimeOffset now)
    {
        Id = Guid.CreateVersion7(now);
        Target = target;
        Type = type;
        Payload = payload;
        CreatedAtUtc = now;
        NextAttemptAtUtc = now;
    }

    /// <summary>Required by EF Core.</summary>
    private IntegrationOutboxEntry()
    {
        Target = Type = Payload = string.Empty;
    }

    public Guid Id { get; private set; }

    public string Target { get; private set; }

    public string Type { get; private set; }

    public string Payload { get; private set; }

    public DateTimeOffset CreatedAtUtc { get; private set; }

    public int Attempts { get; private set; }

    public DateTimeOffset? NextAttemptAtUtc { get; private set; }

    public DateTimeOffset? SentAtUtc { get; private set; }

    public string? LastError { get; private set; }

    public void Sent(DateTimeOffset now)
    {
        Attempts++;
        SentAtUtc = now;
        NextAttemptAtUtc = null;
        LastError = null;
    }

    /// <summary>Backs off 1, 2, 4… minutes (capped at an hour); stops after <see cref="MaxAttempts"/>.</summary>
    public void Failed(string error, DateTimeOffset now)
    {
        Attempts++;
        LastError = error is { Length: > MaxErrorLength } ? error[..MaxErrorLength] : error;
        NextAttemptAtUtc = Attempts >= MaxAttempts ? null : now.AddMinutes(Math.Min(60, 1 << Math.Min(Attempts - 1, 6)));
    }
}
