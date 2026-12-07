using System.Reflection;
using System.Text.Json;
using SouqSharm.Api.Platform;

namespace SouqSharm.ArchitectureTests;

/// <summary>Platform admin (settings): every error code in code has a catalog entry, and the settings never hold secrets.</summary>
public sealed class PlatformErrorCatalogTests
{
    [Fact]
    public void ErrorCodes_ExistInThePlatformCatalog()
    {
        var path = Directory.GetFiles(AppContext.BaseDirectory, "Platform.errors.json", SearchOption.AllDirectories).Single();
        using var document = JsonDocument.Parse(File.ReadAllText(path));
        var catalog = document.RootElement.GetProperty("errors").EnumerateObject().Select(e => e.Name).ToHashSet(StringComparer.Ordinal);
        var inCode = typeof(PlatformErrorCodes).GetNestedTypes()
            .SelectMany(t => t.GetFields(BindingFlags.Public | BindingFlags.Static))
            .Select(f => (string)f.GetRawConstantValue()!)
            .ToHashSet(StringComparer.Ordinal);

        Assert.Equal(catalog.Order(), inCode.Order());
    }

    [Fact]
    public void SettingKeys_AreOnlyTheRuntimeOnes()
    {
        Assert.Equal(
            ["bookings.messageTemplates", "orders.messageTemplates", "platform.languages", "whatsapp.number"],
            PlatformSettingKeys.All.Order(StringComparer.Ordinal));
        Assert.DoesNotContain(PlatformSettingKeys.All, k => k.Contains("jwt", StringComparison.OrdinalIgnoreCase)
            || k.Contains("key", StringComparison.OrdinalIgnoreCase) || k.Contains("smtp", StringComparison.OrdinalIgnoreCase));
    }
}
