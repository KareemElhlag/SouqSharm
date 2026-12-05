using System.Text.Json;
using System.Text.RegularExpressions;
using SouqSharm.SharedKernel.Primitives;
using SouqSharm.SharedServices.Contracts.Notifications;

namespace SouqSharm.SharedServices.NotificationCenter.Application.Templates;

/// <summary>
/// All notification templates, loaded from every module's <c>*.notifications.json</c> and checked at startup:
/// every language present, the same {parameters} in every language, known channels, unique keys. A broken file stops
/// the host (like the error catalog). Rendering a template with a missing parameter is a programming error.
/// </summary>
public sealed partial class TemplateCatalog
{
    public static readonly NotificationChannel[] SupportedChannels = [NotificationChannel.InApp, NotificationChannel.Email];

    private readonly Dictionary<string, NotificationTemplate> _templates;

    private TemplateCatalog(Dictionary<string, NotificationTemplate> templates) => _templates = templates;

    public IReadOnlyCollection<NotificationTemplate> All => _templates.Values;

    /// <summary>Reads every *.notifications.json under <paramref name="directory"/> (the app folder).</summary>
    public static TemplateCatalog LoadFrom(string directory)
    {
        var files = Directory.GetFiles(directory, "*.notifications.json", SearchOption.AllDirectories);
        return Load(files.Select(f => (Path.GetFileName(f), File.ReadAllText(f))));
    }

    public static TemplateCatalog Load(IEnumerable<(string Source, string Json)> files)
    {
        ArgumentNullException.ThrowIfNull(files);
        var templates = new Dictionary<string, NotificationTemplate>(StringComparer.Ordinal);
        var errors = new List<string>();
        foreach (var (source, json) in files)
        {
            JsonDocument document;
            try
            {
                document = JsonDocument.Parse(json);
            }
            catch (JsonException exception)
            {
                errors.Add($"{source}: invalid JSON ({exception.Message})");
                continue;
            }

            using (document)
            {
                if (!document.RootElement.TryGetProperty("templates", out var list) || list.ValueKind != JsonValueKind.Object)
                {
                    errors.Add($"{source}: missing \"templates\" object");
                    continue;
                }

                foreach (var entry in list.EnumerateObject())
                {
                    var template = Parse(source, entry, errors);
                    if (template is not null && !templates.TryAdd(template.Key, template))
                    {
                        errors.Add($"{source}: duplicate template key {template.Key}");
                    }
                }
            }
        }

        if (errors.Count > 0)
        {
            throw new InvalidOperationException("Notification templates are invalid:" + Environment.NewLine + string.Join(Environment.NewLine, errors));
        }

        return new TemplateCatalog(templates);
    }

    public bool TryGet(string key, out NotificationTemplate template) => _templates.TryGetValue(key, out template!);

    /// <summary>Fills the parameters. Values are plain text (the email layout HTML-encodes them).</summary>
    public static RenderedMessage Render(NotificationTemplate template, LanguageCode language, IReadOnlyDictionary<string, string> parameters)
    {
        ArgumentNullException.ThrowIfNull(template);
        ArgumentNullException.ThrowIfNull(parameters);
        var missing = template.Parameters.Where(p => !parameters.ContainsKey(p)).ToArray();
        if (missing.Length > 0)
        {
            throw new InvalidOperationException($"Template {template.Key} needs parameter(s): {string.Join(", ", missing)}.");
        }

        var title = template.Titles.TryGetValue(language, out var t) ? t : template.Titles[LanguageCode.English];
        var body = template.Bodies.TryGetValue(language, out var b) ? b : template.Bodies[LanguageCode.English];
        return new RenderedMessage(Fill(title, parameters), Fill(body, parameters));
    }

    private static string Fill(string text, IReadOnlyDictionary<string, string> parameters) =>
        Placeholder().Replace(text, match => parameters[match.Groups[1].Value]);

    private static NotificationTemplate? Parse(string source, JsonProperty entry, List<string> errors)
    {
        var key = entry.Name;
        var element = entry.Value;
        var channels = new List<NotificationChannel>();
        if (element.TryGetProperty("channels", out var channelList) && channelList.ValueKind == JsonValueKind.Array)
        {
            foreach (var value in channelList.EnumerateArray())
            {
                if (Enum.TryParse<NotificationChannel>(value.GetString(), ignoreCase: false, out var channel) && SupportedChannels.Contains(channel))
                {
                    channels.Add(channel);
                }
                else
                {
                    errors.Add($"{source}: {key}: unsupported channel \"{value}\" (supported: {string.Join(", ", SupportedChannels)})");
                }
            }
        }

        if (channels.Count == 0)
        {
            errors.Add($"{source}: {key}: at least one channel is required");
        }

        var titles = ReadLanguages(source, key, element, "title", errors);
        var bodies = ReadLanguages(source, key, element, "body", errors);
        if (titles is null || bodies is null)
        {
            return null;
        }

        var parameters = Names(titles[LanguageCode.English]).Union(Names(bodies[LanguageCode.English])).ToHashSet(StringComparer.Ordinal);
        foreach (var language in LanguageCode.Defaults)
        {
            var found = Names(titles[language]).Union(Names(bodies[language])).ToHashSet(StringComparer.Ordinal);
            if (!found.SetEquals(parameters))
            {
                errors.Add($"{source}: {key}: {language.ToIsoCode()} uses parameters {{{string.Join(",", found)}}} but English uses {{{string.Join(",", parameters)}}}");
            }
        }

        return new NotificationTemplate(key, channels.Distinct().ToArray(), titles, bodies, parameters);
    }

    private static Dictionary<LanguageCode, string>? ReadLanguages(string source, string key, JsonElement element, string field, List<string> errors)
    {
        if (!element.TryGetProperty(field, out var texts) || texts.ValueKind != JsonValueKind.Object)
        {
            errors.Add($"{source}: {key}: missing \"{field}\"");
            return null;
        }

        var result = new Dictionary<LanguageCode, string>();
        foreach (var language in LanguageCode.Defaults)
        {
            if (texts.TryGetProperty(language.ToIsoCode(), out var text) && !string.IsNullOrWhiteSpace(text.GetString()))
            {
                result[language] = text.GetString()!;
            }
            else
            {
                errors.Add($"{source}: {key}: \"{field}\" has no {language.ToIsoCode()} text");
            }
        }

        // Other languages present in the file are read too (a language added in the settings, no code change).
        foreach (var property in texts.EnumerateObject())
        {
            if (LanguageCode.TryParse(property.Name, out var extra) && !result.ContainsKey(extra) && !string.IsNullOrWhiteSpace(property.Value.GetString()))
            {
                result[extra] = property.Value.GetString()!;
            }
        }

        return LanguageCode.Defaults.All(result.ContainsKey) ? result : null;
    }

    private static IEnumerable<string> Names(string text) =>
        Placeholder().Matches(text).Select(m => m.Groups[1].Value);

    [GeneratedRegex(@"\{([A-Za-z][A-Za-z0-9]*)\}")]
    private static partial Regex Placeholder();
}
