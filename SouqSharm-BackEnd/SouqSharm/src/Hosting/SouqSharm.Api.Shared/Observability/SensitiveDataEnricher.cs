using Serilog.Core;
using Serilog.Events;
using SouqSharm.SharedKernel.Primitives;

namespace SouqSharm.Api.Shared.Observability;

/// <summary>
/// Last line of defence for every log event: a property named like a secret (password, token, code, hash …) is replaced
/// with "***", and contact data (email, phone, recipient, identifier) is partly hidden — also inside destructured
/// objects, dictionaries and lists ({@Command}). Same rules as the audit trail (<see cref="SensitiveData"/>).
/// </summary>
public sealed class SensitiveDataEnricher : ILogEventEnricher
{
    public void Enrich(LogEvent logEvent, ILogEventPropertyFactory propertyFactory)
    {
        ArgumentNullException.ThrowIfNull(logEvent);
        var replacements = new List<LogEventProperty>();
        foreach (var (name, value) in logEvent.Properties)
        {
            var masked = Mask(name, value);
            if (!ReferenceEquals(masked, value))
            {
                replacements.Add(new LogEventProperty(name, masked));
            }
        }

        foreach (var property in replacements)
        {
            logEvent.AddOrUpdateProperty(property);
        }
    }

    /// <summary>The value with secrets and contact data hidden; the same instance when nothing changed.</summary>
    private static LogEventPropertyValue Mask(string name, LogEventPropertyValue value, int depth = 0)
    {
        if (SensitiveData.IsSecret(name))
        {
            return new ScalarValue(SensitiveData.Redacted);
        }

        if (depth > 8)
        {
            return value;
        }

        switch (value)
        {
            case ScalarValue { Value: string text } when SensitiveData.IsContact(name):
                return new ScalarValue(SensitiveData.MaskContact(text));
            case StructureValue structure:
                var properties = structure.Properties.Select(p => new LogEventProperty(p.Name, Mask(p.Name, p.Value, depth + 1))).ToList();
                return properties.Zip(structure.Properties).All(x => ReferenceEquals(x.First.Value, x.Second.Value))
                    ? value
                    : new StructureValue(properties, structure.TypeTag);
            case DictionaryValue dictionary:
                var entries = dictionary.Elements
                    .Select(e => KeyValuePair.Create(e.Key, Mask(e.Key.Value?.ToString() ?? string.Empty, e.Value, depth + 1)))
                    .ToList();
                return entries.Zip(dictionary.Elements).All(x => ReferenceEquals(x.First.Value, x.Second.Value))
                    ? value
                    : new DictionaryValue(entries);
            case SequenceValue sequence:
                var items = sequence.Elements.Select(e => Mask(name, e, depth + 1)).ToList();
                return items.Zip(sequence.Elements).All(x => ReferenceEquals(x.First, x.Second)) ? value : new SequenceValue(items);
            default:
                return value;
        }
    }
}
