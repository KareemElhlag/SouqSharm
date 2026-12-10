using System.Text.Json;
using System.Text.Json.Serialization;
using SouqSharm.SharedKernel.Domain;

namespace SouqSharm.SharedKernel.Infrastructure.Events;

/// <summary>
/// Turns a domain event into its stored form (type name + JSON payload) and back. The type name is
/// "Full.Type.Name, AssemblyName" without a version, so it survives assembly version changes; renaming or moving an
/// event type orphans its pending rows (they retry, then go Dead with the reason recorded), so treat event type
/// names and payload property names as a stored contract: add properties, do not rename or remove them while rows
/// may be pending. Enums are stored as names, so reordering enum members does not corrupt pending events.
/// Deserialization never throws for a stored row: an unknown type or an unreadable payload comes back as an error
/// string for the dispatcher to record, so one bad row cannot stop the worker.
/// </summary>
public static class DomainEventSerializer
{
    private static readonly JsonSerializerOptions Options = new()
    {
        Converters = { new JsonStringEnumConverter() },
    };

    public static (string EventType, string Payload) Serialize(IDomainEvent domainEvent)
    {
        ArgumentNullException.ThrowIfNull(domainEvent);
        var type = domainEvent.GetType();
        var eventType = $"{type.FullName}, {type.Assembly.GetName().Name}";
        if (eventType.Length > DomainEventOutboxEntry.MaxEventTypeLength)
        {
            throw new InvalidOperationException($"Domain event type name '{eventType}' is too long to store.");
        }

        return (eventType, JsonSerializer.Serialize(domainEvent, type, Options));
    }

    /// <summary>The event, or null with <paramref name="error"/> saying why the stored row cannot be delivered.</summary>
    public static IDomainEvent? TryDeserialize(DomainEventOutboxEntry entry, out string? error)
    {
        ArgumentNullException.ThrowIfNull(entry);
        error = null;

        Type? type;
        try
        {
            type = Type.GetType(entry.EventType, throwOnError: false);
        }
        catch (Exception exception) when (exception is not OutOfMemoryException)
        {
            error = $"Event type '{entry.EventType}' cannot be loaded: {exception.GetType().Name}.";
            return null;
        }

        if (type is null || type.IsAbstract || !typeof(IDomainEvent).IsAssignableFrom(type))
        {
            error = $"Unknown domain event type '{entry.EventType}'.";
            return null;
        }

        try
        {
            if (JsonSerializer.Deserialize(entry.Payload, type, Options) is not IDomainEvent domainEvent)
            {
                error = $"Payload of '{entry.EventType}' deserialized to nothing.";
                return null;
            }

            if (domainEvent.EventId != entry.Id)
            {
                error = $"Payload event id {domainEvent.EventId} does not match outbox row {entry.Id}.";
                return null;
            }

            return domainEvent;
        }
        catch (Exception exception) when (exception is JsonException or NotSupportedException or InvalidOperationException)
        {
            error = $"Payload of '{entry.EventType}' cannot be read: {exception.GetType().Name}: {exception.Message}";
            return null;
        }
    }
}
