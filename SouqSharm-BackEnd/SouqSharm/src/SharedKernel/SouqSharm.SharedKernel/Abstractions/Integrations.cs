using SouqSharm.SharedKernel.Results;

namespace SouqSharm.SharedKernel.Abstractions;

/// <summary>A message received from an external system (webhook body, queue message), as given to its handler.</summary>
/// <param name="Source">The external system ("erp", "payments"…), lower case.</param>
/// <param name="MessageId">The sender's id for the message: the same id twice is the same message.</param>
public sealed record InboundMessage(string Source, string MessageId, string Type, string Payload, DateTimeOffset ReceivedAtUtc);

/// <summary>Handles the inbound messages of one source. None is registered in v1 (foundation only).</summary>
public interface IInboundIntegrationHandler
{
    string Source { get; }

    Task<Result> HandleAsync(InboundMessage message, CancellationToken cancellationToken = default);
}

public enum InboxOutcome
{
    /// <summary>Recorded and handled.</summary>
    Processed = 1,

    /// <summary>Same source and message id seen before: nothing done again.</summary>
    Duplicate = 2,

    /// <summary>Recorded, but no handler is registered for the source.</summary>
    NoHandler = 3,

    /// <summary>Recorded; the handler returned a failure (kept on the row).</summary>
    Failed = 4,
}

/// <summary>
/// Entry point for inbound messages: records each (source, message id) once and hands it to the source's handler, so a
/// retried delivery is not handled twice. Only a SHA-256 of the payload is stored, never the payload.
/// </summary>
public interface IIntegrationInbox
{
    Task<InboxOutcome> ReceiveAsync(string source, string messageId, string type, string payload, CancellationToken cancellationToken = default);
}

/// <summary>A message waiting to be sent to an external system.</summary>
public sealed record OutboundMessage(Guid Id, string Target, string Type, string Payload, int Attempt);

/// <summary>Sends the outbound messages of one target. None is registered in v1 (foundation only).</summary>
public interface IOutboundIntegrationSender
{
    string Target { get; }

    Task<Result> SendAsync(OutboundMessage message, CancellationToken cancellationToken = default);
}

/// <summary>Queues a message for an external system; a dispatcher sends it later with retries (only to registered targets).</summary>
public interface IIntegrationOutbox
{
    Task<Guid> EnqueueAsync(string target, string type, string payload, CancellationToken cancellationToken = default);
}
