using System.Reflection;
using SouqSharm.Listings.Domain.Errors;
using SouqSharm.Listings.Domain.Products;
using SouqSharm.SharedKernel.Errors;

namespace SouqSharm.Listings.UnitTests;

public sealed class CodesAndCatalogTests
{
    [Theory]
    [InlineData("4006381333931")]
    [InlineData("036000291452")]
    [InlineData("73513537")]
    [InlineData("10012345678902")]
    public void Barcode_AcceptsValidGtins(string value) => Assert.True(Barcode.Create(value).IsSuccess);

    [Theory]
    [InlineData("4006381333932")]
    [InlineData("12345")]
    [InlineData("40063813339A1")]
    [InlineData(null)]
    public void Barcode_RejectsBadValues(string? value) =>
        Assert.Equal(ListingsErrorCodes.Barcode.Invalid, Barcode.Create(value).Error.Code);

    [Theory]
    [InlineData(" ts-red_1.m ", "TS-RED_1.M")]
    public void Sku_IsTrimmedAndUpperCased(string value, string expected) => Assert.Equal(expected, Sku.Create(value).Value.Value);

    [Theory]
    [InlineData("")]
    [InlineData("has space")]
    [InlineData("قميص")]
    public void Sku_RejectsBadValues(string value) => Assert.Equal(ListingsErrorCodes.Sku.Invalid, Sku.Create(value).Error.Code);

    [Fact]
    public void ErrorCatalog_MatchesTheCodes()
    {
        var catalog = ErrorCatalog.FromJson(Directory
            .GetFiles(AppContext.BaseDirectory, "*.errors.json", SearchOption.AllDirectories)
            .Select(path => new ErrorCatalogSource(Path.GetFileName(path), File.ReadAllText(path))));

        var inCode = typeof(ListingsErrorCodes).GetNestedTypes()
            .SelectMany(t => t.GetFields(BindingFlags.Public | BindingFlags.Static))
            .Where(f => f.IsLiteral)
            .Select(f => (string)f.GetRawConstantValue()!)
            .ToHashSet(StringComparer.Ordinal);
        var inCatalog = catalog.All.Where(d => d.Module == "Listings").Select(d => d.Code).ToHashSet(StringComparer.Ordinal);

        Assert.NotEmpty(inCode);
        Assert.Empty(inCode.Except(inCatalog));
        Assert.Empty(inCatalog.Except(inCode));
    }
}
