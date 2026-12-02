using System.Diagnostics.CodeAnalysis;
using System.Text.Json;
using System.Text.RegularExpressions;
using SouqSharm.SharedKernel.Abstractions;
using SouqSharm.SharedKernel.Primitives;
using SouqSharm.SharedKernel.Results;

namespace SouqSharm.SharedKernel.Errors;

/// <summary>
/// All module catalogs merged into one lookup. Built once at startup by <see cref="FromJson"/>,
/// which validates every rule and throws <see cref="ErrorCatalogException"/> listing all violations.
/// No file I/O here: the host reads the files and passes their content.
/// </summary>
public sealed partial class ErrorCatalog : IErrorCatalog
{
    /// <summary>
    /// Every built-in catalog has these (the default platform languages). A language added later in the settings falls
    /// back to English until its messages are added to the catalogs (data, no code).
    /// </summary>
    public static readonly IReadOnlyList<LanguageCode> RequiredLanguages = LanguageCode.Defaults;

    private readonly Dictionary<string, ErrorDefinition> _definitions;

    private ErrorCatalog(Dictionary<string, ErrorDefinition> definitions)
    {
        _definitions = definitions;
    }

    public IReadOnlyCollection<ErrorDefinition> All => _definitions.Values;

    public bool TryGet(string code, [NotNullWhen(true)] out ErrorDefinition? definition) =>
        _definitions.TryGetValue(code, out definition);

    public static ErrorCatalog FromJson(IEnumerable<ErrorCatalogSource> sources)
    {
        ArgumentNullException.ThrowIfNull(sources);

        var violations = new List<string>();
        var definitions = new Dictionary<string, ErrorDefinition>(StringComparer.Ordinal);
        var sourceCount = 0;

        foreach (var source in sources)
        {
            sourceCount++;
            ParseSource(source, definitions, violations);
        }

        if (sourceCount == 0)
        {
            violations.Add("No error catalog files were found.");
        }

        if (violations.Count > 0)
        {
            throw new ErrorCatalogException(violations);
        }

        return new ErrorCatalog(definitions);
    }

    private static void ParseSource(
        ErrorCatalogSource source,
        Dictionary<string, ErrorDefinition> definitions,
        List<string> violations)
    {
        JsonDocument document;
        try
        {
            document = JsonDocument.Parse(source.Json);
        }
        catch (JsonException ex)
        {
            violations.Add($"{source.Name}: invalid JSON ({ex.Message})");
            return;
        }

        using (document)
        {
            var root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object)
            {
                violations.Add($"{source.Name}: root must be an object.");
                return;
            }

            var module = ReadString(root, "module");
            if (string.IsNullOrWhiteSpace(module))
            {
                violations.Add($"{source.Name}: 'module' is required.");
                return;
            }

            if (!root.TryGetProperty("prefixes", out var prefixesElement) || prefixesElement.ValueKind != JsonValueKind.Array)
            {
                violations.Add($"{source.Name}: 'prefixes' must be an array.");
                return;
            }

            var prefixes = prefixesElement.EnumerateArray()
                .Where(p => p.ValueKind == JsonValueKind.String)
                .Select(p => p.GetString()!)
                .ToHashSet(StringComparer.Ordinal);

            if (!root.TryGetProperty("errors", out var errorsElement) || errorsElement.ValueKind != JsonValueKind.Object)
            {
                violations.Add($"{source.Name}: 'errors' must be an object.");
                return;
            }

            foreach (var property in errorsElement.EnumerateObject())
            {
                var location = $"{source.Name}: {property.Name}";
                var definition = ParseError(module, property, prefixes, location, violations);

                if (definition is not null && !definitions.TryAdd(definition.Code, definition))
                {
                    violations.Add($"{location}: duplicate key.");
                }
            }
        }
    }

    private static ErrorDefinition? ParseError(
        string module,
        JsonProperty property,
        HashSet<string> prefixes,
        string location,
        List<string> violations)
    {
        var before = violations.Count;
        var key = property.Name;
        var element = property.Value;

        if (element.ValueKind != JsonValueKind.Object)
        {
            violations.Add($"{location}: must be an object.");
            return null;
        }

        if (!KeyPattern().IsMatch(key))
        {
            violations.Add($"{location}: key must be <PREFIX>.<Entity>.<Reason> or <PREFIX>.<Reason>.");
        }
        else if (!prefixes.Contains(key[..key.IndexOf('.', StringComparison.Ordinal)]))
        {
            violations.Add($"{location}: prefix is not registered for module '{module}'.");
        }

        var typeText = ReadString(element, "type");
        var type = ErrorType.Failure;
        if (typeText is not null && Enum.GetNames<ErrorType>().Contains(typeText, StringComparer.Ordinal))
        {
            type = Enum.Parse<ErrorType>(typeText);
        }
        else
        {
            violations.Add($"{location}: invalid 'type' '{typeText}'.");
        }

        var httpStatus = 0;
        if (!element.TryGetProperty("httpStatus", out var statusElement)
            || statusElement.ValueKind != JsonValueKind.Number
            || !statusElement.TryGetInt32(out httpStatus)
            || httpStatus is < 400 or > 599)
        {
            violations.Add($"{location}: 'httpStatus' must be a number between 400 and 599.");
        }

        var parameters = new List<string>();
        if (element.TryGetProperty("parameters", out var parametersElement))
        {
            if (parametersElement.ValueKind != JsonValueKind.Array)
            {
                violations.Add($"{location}: 'parameters' must be an array.");
            }
            else
            {
                parameters.AddRange(parametersElement.EnumerateArray()
                    .Where(p => p.ValueKind == JsonValueKind.String)
                    .Select(p => p.GetString()!));
            }
        }

        var messages = new Dictionary<LanguageCode, string>();
        if (!element.TryGetProperty("messages", out var messagesElement) || messagesElement.ValueKind != JsonValueKind.Object)
        {
            violations.Add($"{location}: 'messages' must be an object.");
        }
        else
        {
            foreach (var message in messagesElement.EnumerateObject())
            {
                if (!LanguageCodeExtensions.TryParseIsoCode(message.Name, out var language))
                {
                    violations.Add($"{location}: unsupported language '{message.Name}'.");
                    continue;
                }

                var text = message.Value.ValueKind == JsonValueKind.String ? message.Value.GetString() : null;
                if (string.IsNullOrWhiteSpace(text))
                {
                    violations.Add($"{location}: empty message for '{message.Name}'.");
                    continue;
                }

                messages[language] = text;
            }
        }

        foreach (var language in RequiredLanguages.Where(l => !messages.ContainsKey(l)))
        {
            violations.Add($"{location}: missing '{language.ToIsoCode()}' message.");
        }

        var declared = parameters.ToHashSet(StringComparer.Ordinal);
        foreach (var (language, text) in messages)
        {
            var used = PlaceholderPattern().Matches(text)
                .Select(m => m.Groups[1].Value)
                .ToHashSet(StringComparer.Ordinal);

            if (!used.SetEquals(declared))
            {
                violations.Add($"{location}: placeholders in '{language.ToIsoCode()}' do not match 'parameters'.");
            }
        }

        var deprecated = element.TryGetProperty("deprecated", out var deprecatedElement)
            && deprecatedElement.ValueKind == JsonValueKind.True;

        if (violations.Count > before)
        {
            return null;
        }

        return new ErrorDefinition(key, module, type, httpStatus, parameters, messages, deprecated);
    }

    private static string? ReadString(JsonElement element, string name) =>
        element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String
            ? value.GetString()
            : null;

    // <PREFIX>.<Entity>.<Reason>, or <PREFIX>.<Reason> for entity-less general errors (e.g. GEN.Unexpected).
    [GeneratedRegex(@"^[A-Z]{2,5}(\.[A-Z][A-Za-z0-9]*){1,2}$")]
    private static partial Regex KeyPattern();

    [GeneratedRegex(@"\{([A-Za-z0-9_]+)\}")]
    private static partial Regex PlaceholderPattern();
}
