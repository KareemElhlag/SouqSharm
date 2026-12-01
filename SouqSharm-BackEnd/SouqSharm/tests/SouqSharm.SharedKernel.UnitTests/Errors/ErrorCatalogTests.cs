using System.Reflection;
using SouqSharm.SharedKernel.Errors;
using SouqSharm.SharedKernel.Results;

namespace SouqSharm.SharedKernel.UnitTests;

/// <summary>Checks the real catalog files copied to the test output (docs/build/05-error-catalog.md, section 7).</summary>
public sealed class ErrorCatalogTests
{
    private static readonly Dictionary<ErrorType, int> DefaultHttpStatus = new()
    {
        [ErrorType.Validation] = 400,
        [ErrorType.Unauthorized] = 401,
        [ErrorType.Forbidden] = 403,
        [ErrorType.NotFound] = 404,
        [ErrorType.Conflict] = 409,
        [ErrorType.TooManyRequests] = 429,
        [ErrorType.Unavailable] = 503,
        [ErrorType.Failure] = 500,
    };

    [Fact]
    public void RealCatalogs_LoadWithoutViolations()
    {
        var violations = new List<string>();
        try
        {
            LoadRealCatalog();
        }
        catch (ErrorCatalogException ex)
        {
            violations.AddRange(ex.Violations);
        }

        Assert.Empty(violations);
    }

    [Fact]
    public void SharedKernelCodes_MatchSharedKernelCatalog_BothWays()
    {
        var inCode = typeof(SharedKernelErrorCodes)
            .GetNestedTypes()
            .SelectMany(t => t.GetFields(BindingFlags.Public | BindingFlags.Static))
            .Where(f => f.IsLiteral)
            .Select(f => (string)f.GetRawConstantValue()!)
            .ToHashSet(StringComparer.Ordinal);

        var inCatalog = LoadRealCatalog().All
            .Where(d => d.Module == "SharedKernel")
            .Select(d => d.Code)
            .ToHashSet(StringComparer.Ordinal);

        Assert.Empty(inCode.Except(inCatalog));
        Assert.Empty(inCatalog.Except(inCode));
    }

    [Fact]
    public void HttpStatus_MatchesDefaultMappingForType()
    {
        var violations = LoadRealCatalog().All
            .Where(d => DefaultHttpStatus[d.Type] != d.HttpStatus)
            .Select(d => $"{d.Code}: {d.Type}/{d.HttpStatus}");

        Assert.Empty(violations);
    }

    private static ErrorCatalog LoadRealCatalog() =>
        ErrorCatalog.FromJson(Directory
            .GetFiles(AppContext.BaseDirectory, "*.errors.json", SearchOption.AllDirectories)
            .Select(path => new ErrorCatalogSource(Path.GetFileName(path), File.ReadAllText(path))));
}
