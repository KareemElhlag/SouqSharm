namespace SouqSharm.SharedKernel.Infrastructure.Auditing;

/// <summary>One row of the append-only audit trail (table audit.audit_entries). Never updated or deleted by the application.</summary>
public sealed class AuditEntry
{
    public const int MaxActionLength = 100;
    public const int MaxEntityTypeLength = 100;
    public const int MaxEntityIdLength = 100;
    public const int MaxIpAddressLength = 64;
    public const int MaxUserAgentLength = 512;

    private AuditEntry()
    {
        Action = null!;
    }

    public Guid Id { get; private set; }

    public DateTimeOffset OccurredAtUtc { get; private set; }

    public Guid? ActorUserId { get; private set; }

    /// <summary>"user" when a signed-in user acted, otherwise "system".</summary>
    public string ActorType { get; private set; } = "system";

    /// <summary>"identity.login.failed", or "{entity}.created|updated|deleted" for entity changes.</summary>
    public string Action { get; private set; }

    public string? EntityType { get; private set; }

    public string? EntityId { get; private set; }

    /// <summary>JSON: old/new values for changes, or event details. Secrets are already masked.</summary>
    public string? Details { get; private set; }

    public string? TraceId { get; private set; }

    public string? IpAddress { get; private set; }

    public string? UserAgent { get; private set; }

    public static AuditEntry Create(
        DateTimeOffset now,
        string action,
        string? entityType,
        string? entityId,
        string? details,
        Guid? actorUserId,
        bool actorIsSignedIn,
        string? traceId,
        string? ipAddress,
        string? userAgent)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(action);
        return new AuditEntry
        {
            Id = Guid.CreateVersion7(now),
            OccurredAtUtc = now,
            Action = Cut(action, MaxActionLength)!,
            EntityType = Cut(entityType, MaxEntityTypeLength),
            EntityId = Cut(entityId, MaxEntityIdLength),
            Details = details,
            ActorUserId = actorUserId,
            ActorType = actorIsSignedIn ? "user" : "system",
            TraceId = traceId,
            IpAddress = Cut(ipAddress, MaxIpAddressLength),
            UserAgent = Cut(userAgent, MaxUserAgentLength),
        };
    }

    private static string? Cut(string? value, int max) => value is null || value.Length <= max ? value : value[..max];
}
