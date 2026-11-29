namespace SouqSharm.SharedKernel.Errors;

/// <summary>Thrown at startup when one or more catalogs break the rules in docs/build/05-error-catalog.md.</summary>
public sealed class ErrorCatalogException : Exception
{
    public ErrorCatalogException(IReadOnlyList<string> violations)
        : base("The error catalog is invalid:" + Environment.NewLine + string.Join(Environment.NewLine, violations))
    {
        Violations = violations;
    }

    public IReadOnlyList<string> Violations { get; }
}
