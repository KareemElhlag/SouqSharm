using SouqSharm.SharedKernel.Errors;
using SouqSharm.SharedKernel.Primitives;
using SouqSharm.SharedKernel.Results;

namespace SouqSharm.SharedKernel.UnitTests;

/// <summary>Proves the loader rejects each kind of broken catalog (fail fast at startup).</summary>
public sealed class ErrorCatalogValidationTests
{
    private const string ValidError = """
        "TST.Item.Missing": {
          "type": "NotFound",
          "httpStatus": 404,
          "messages": { "en": "Item missing.", "ar": "العنصر غير موجود.", "ru": "Элемент не найден." }
        }
        """;

    [Fact]
    public void ValidCatalog_Loads()
    {
        var catalog = ErrorCatalog.FromJson([Source(ValidError)]);

        Assert.True(catalog.TryGet("TST.Item.Missing", out var definition));
        Assert.Equal(ErrorType.NotFound, definition.Type);
        Assert.Equal(404, definition.HttpStatus);
        Assert.Equal("Test", definition.Module);
        Assert.Equal(3, definition.Messages.Count);
    }

    [Fact]
    public void NoSources_IsRejected()
    {
        AssertRejected([], "No error catalog");
    }

    [Fact]
    public void InvalidJson_IsRejected()
    {
        AssertRejected([new ErrorCatalogSource("broken.json", "{ not json")], "invalid JSON");
    }

    [Fact]
    public void DuplicateKeyAcrossFiles_IsRejected()
    {
        AssertRejected([Source(ValidError, "a.json"), Source(ValidError, "b.json")], "duplicate key");
    }

    [Fact]
    public void UnregisteredPrefix_IsRejected()
    {
        AssertRejected([Source(ValidError, prefixes: "\"OTH\"")], "prefix is not registered");
    }

    [Fact]
    public void BadKeyFormat_IsRejected()
    {
        AssertRejected([Source(ValidError.Replace("TST.Item.Missing", "tst.item", StringComparison.Ordinal))], "key must be");
    }

    [Fact]
    public void InvalidType_IsRejected()
    {
        AssertRejected([Source(ValidError.Replace("\"NotFound\"", "\"Oops\"", StringComparison.Ordinal))], "invalid 'type'");
    }

    [Fact]
    public void MissingLanguage_IsRejected()
    {
        var withoutRussian = ValidError.Replace(", \"ru\": \"Элемент не найден.\"", string.Empty, StringComparison.Ordinal);

        AssertRejected([Source(withoutRussian)], "missing 'ru'");
    }

    [Fact]
    public void PlaceholderMismatch_IsRejected()
    {
        var withParameter = ValidError.Replace("\"httpStatus\": 404,", "\"httpStatus\": 404, \"parameters\": [\"id\"],", StringComparison.Ordinal);

        AssertRejected([Source(withParameter)], "placeholders");
    }

    [Fact]
    public void FormatMessage_ReplacesParameters_InRequestedLanguage()
    {
        var definition = Definition(new Dictionary<LanguageCode, string>
        {
            [LanguageCode.English] = "Currency '{code}' is not supported.",
            [LanguageCode.Arabic] = "العملة '{code}' غير مدعومة.",
        });

        var message = definition.FormatMessage(LanguageCode.Arabic, new Dictionary<string, string> { ["code"] = "XYZ" });

        Assert.Equal("العملة 'XYZ' غير مدعومة.", message);
    }

    [Fact]
    public void FormatMessage_FallsBackToEnglish()
    {
        var definition = Definition(new Dictionary<LanguageCode, string>
        {
            [LanguageCode.English] = "Currency '{code}' is not supported.",
        });

        var message = definition.FormatMessage(LanguageCode.Russian, new Dictionary<string, string> { ["code"] = "XYZ" });

        Assert.Equal("Currency 'XYZ' is not supported.", message);
    }

    private static ErrorDefinition Definition(IReadOnlyDictionary<LanguageCode, string> messages) =>
        new("SK.Currency.NotSupported", "SharedKernel", ErrorType.Validation, 400, ["code"], messages, Deprecated: false);

    private static ErrorCatalogSource Source(string errorsJson, string name = "test.errors.json", string prefixes = "\"TST\"") =>
        new(name, $$"""
            { "module": "Test", "version": "1.0.0", "prefixes": [{{prefixes}}], "errors": { {{errorsJson}} } }
            """);

    private static void AssertRejected(ErrorCatalogSource[] sources, string expectedViolation)
    {
        var exception = Assert.Throws<ErrorCatalogException>(() => ErrorCatalog.FromJson(sources));

        Assert.Contains(exception.Violations, v => v.Contains(expectedViolation, StringComparison.Ordinal));
    }
}
