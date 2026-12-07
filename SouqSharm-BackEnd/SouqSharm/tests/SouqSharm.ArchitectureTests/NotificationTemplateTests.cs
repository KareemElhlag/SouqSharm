using System.Reflection;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace SouqSharm.ArchitectureTests;

/// <summary>
/// Every notification key a module sends (the constants of its *Notifications class) has a template in a
/// *.notifications.json with a title and a body in ar, en and ru, all using the same {parameters}.
/// </summary>
public sealed partial class NotificationTemplateTests
{
    private static readonly string[] Languages = ["ar", "en", "ru"];

    private static readonly Type[] KeyClasses =
    [
        typeof(SouqSharm.Identity.Domain.Notifications.IdentityNotifications),
        typeof(SouqSharm.Stores.Domain.Notifications.StoresNotifications),
        typeof(SouqSharm.Listings.Domain.Notifications.ListingsNotifications),
        typeof(SouqSharm.Commerce.Domain.Notifications.CommerceNotifications),
        typeof(SouqSharm.Bookables.Domain.Notifications.BookablesNotifications),
    ];

    [Fact]
    public void EveryKeyInCode_HasATemplate_InEveryLanguage()
    {
        var templates = Templates();
        var problems = new List<string>();
        foreach (var key in KeyClasses
            .SelectMany(t => t.GetFields(BindingFlags.Public | BindingFlags.Static))
            .Where(f => f.IsLiteral)
            .Select(f => (string)f.GetRawConstantValue()!))
        {
            if (!templates.TryGetValue(key, out var template))
            {
                problems.Add($"{key}: no template");
                continue;
            }

            foreach (var part in new[] { "title", "body" })
            {
                if (!template.TryGetProperty(part, out var texts))
                {
                    problems.Add($"{key}: no {part}");
                    continue;
                }

                var english = Parameters(texts, "en");
                foreach (var language in Languages)
                {
                    if (!texts.TryGetProperty(language, out var text) || string.IsNullOrWhiteSpace(text.GetString()))
                    {
                        problems.Add($"{key}: {part} has no {language} text");
                    }
                    else if (!Parameters(texts, language).SetEquals(english))
                    {
                        problems.Add($"{key}: {part} in {language} uses other parameters than English");
                    }
                }
            }
        }

        Assert.True(problems.Count == 0, string.Join(Environment.NewLine, problems));
    }

    [Fact]
    public void NewModuleTemplates_AreCopiedNextToTheApi()
    {
        var files = Directory.GetFiles(AppContext.BaseDirectory, "*.notifications.json", SearchOption.AllDirectories)
            .Select(Path.GetFileName)
            .ToHashSet(StringComparer.Ordinal);

        Assert.Superset(new HashSet<string?>(StringComparer.Ordinal) { "Stores.notifications.json", "Listings.notifications.json", "Commerce.notifications.json" }, files);
    }

    private static Dictionary<string, JsonElement> Templates()
    {
        var templates = new Dictionary<string, JsonElement>(StringComparer.Ordinal);
        foreach (var path in Directory.GetFiles(AppContext.BaseDirectory, "*.notifications.json", SearchOption.AllDirectories))
        {
            using var document = JsonDocument.Parse(File.ReadAllText(path));
            foreach (var template in document.RootElement.GetProperty("templates").EnumerateObject())
            {
                templates[template.Name] = template.Value.Clone();
            }
        }

        return templates;
    }

    private static HashSet<string> Parameters(JsonElement texts, string language) =>
        texts.TryGetProperty(language, out var text)
            ? Placeholder().Matches(text.GetString() ?? string.Empty).Select(m => m.Groups[1].Value).ToHashSet(StringComparer.Ordinal)
            : [];

    [GeneratedRegex(@"\{(\w+)\}")]
    private static partial Regex Placeholder();
}
