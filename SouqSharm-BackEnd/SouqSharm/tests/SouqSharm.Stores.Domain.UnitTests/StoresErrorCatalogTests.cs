using System.Reflection;
using SouqSharm.SharedKernel.Errors;
using SouqSharm.Stores.Domain.Errors;

namespace SouqSharm.Stores.Domain.UnitTests;

/// <summary>Stores.errors.json is valid, in en/ar/ru, and matches StoresErrorCodes both ways.</summary>
public sealed class StoresErrorCatalogTests
{
    [Fact]
    public void Catalog_LoadsWithoutViolations_AndMatchesCodes()
    {
        var catalog = ErrorCatalog.FromJson(Directory
            .GetFiles(AppContext.BaseDirectory, "*.errors.json", SearchOption.AllDirectories)
            .Select(path => new ErrorCatalogSource(Path.GetFileName(path), File.ReadAllText(path))));

        var inCode = typeof(StoresErrorCodes).GetNestedTypes()
            .SelectMany(t => t.GetFields(BindingFlags.Public | BindingFlags.Static))
            .Where(f => f.IsLiteral)
            .Select(f => (string)f.GetRawConstantValue()!)
            .ToHashSet(StringComparer.Ordinal);

        var inCatalog = catalog.All
            .Where(d => d.Module == "Stores")
            .Select(d => d.Code)
            .ToHashSet(StringComparer.Ordinal);

        Assert.NotEmpty(inCode);
        Assert.Empty(inCode.Except(inCatalog));
        Assert.Empty(inCatalog.Except(inCode));
    }
}
