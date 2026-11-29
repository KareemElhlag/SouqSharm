using System.Reflection;
using SouqSharm.Identity.Domain.Errors;
using SouqSharm.SharedKernel.Errors;

namespace SouqSharm.Identity.Domain.UnitTests;

/// <summary>Identity.errors.json is valid and matches IdentityErrorCodes both ways.</summary>
public sealed class IdentityErrorCatalogTests
{
    [Fact]
    public void Catalog_LoadsWithoutViolations_AndMatchesCodes()
    {
        var catalog = ErrorCatalog.FromJson(Directory
            .GetFiles(AppContext.BaseDirectory, "*.errors.json", SearchOption.AllDirectories)
            .Select(path => new ErrorCatalogSource(Path.GetFileName(path), File.ReadAllText(path))));

        var inCode = typeof(IdentityErrorCodes).GetNestedTypes()
            .SelectMany(t => t.GetFields(BindingFlags.Public | BindingFlags.Static))
            .Where(f => f.IsLiteral)
            .Select(f => (string)f.GetRawConstantValue()!)
            .ToHashSet(StringComparer.Ordinal);

        var inCatalog = catalog.All
            .Where(d => d.Module == "Identity")
            .Select(d => d.Code)
            .ToHashSet(StringComparer.Ordinal);

        Assert.Empty(inCode.Except(inCatalog));
        Assert.Empty(inCatalog.Except(inCode));
    }
}
