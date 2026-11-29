using System.Text;
using SouqSharm.SharedKernel.Primitives;
using SouqSharm.SharedKernel.Results;

namespace SouqSharm.SharedKernel.Errors;

/// <summary>One entry of an error catalog, already validated.</summary>
public sealed record ErrorDefinition(
    string Code,
    string Module,
    ErrorType Type,
    int HttpStatus,
    IReadOnlyList<string> Parameters,
    IReadOnlyDictionary<LanguageCode, string> Messages,
    bool Deprecated)
{
    /// <summary>
    /// Message in the requested language (falls back to English, then to the key itself),
    /// with {placeholders} replaced by <paramref name="values"/>.
    /// </summary>
    public string FormatMessage(LanguageCode language, IReadOnlyDictionary<string, string>? values = null)
    {
        if (!Messages.TryGetValue(language, out var template)
            && !Messages.TryGetValue(LanguageCode.English, out template))
        {
            template = Code;
        }

        if (values is null || values.Count == 0)
        {
            return template;
        }

        var message = new StringBuilder(template);
        foreach (var (name, value) in values)
        {
            message.Replace("{" + name + "}", value);
        }

        return message.ToString();
    }
}
