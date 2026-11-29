using System.Collections.ObjectModel;
using SouqSharm.SharedKernel.Errors;

namespace SouqSharm.SharedKernel.Results;

/// <summary>
/// A business error as seen by code: a catalog key, optional message parameters, and an optional field.
/// It carries no message text and no HTTP status — those come from the module's error catalog
/// (see docs/build/05-error-catalog.md).
/// </summary>
public record Error
{
    private static readonly IReadOnlyDictionary<string, string> NoParameters =
        ReadOnlyDictionary<string, string>.Empty;

    /// <summary>No error. Used only by successful results.</summary>
    public static readonly Error None = new();

    /// <summary>A required value was null.</summary>
    public static readonly Error NullValue = new(SharedKernelErrorCodes.General.NullValue);

    /// <param name="code">Catalog key, taken from the module's ErrorCodes class.</param>
    /// <param name="parameters">Values for the message placeholders, e.g. ("code", "XYZ").</param>
    public Error(string code, params ReadOnlySpan<(string Name, string Value)> parameters)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(code);
        Code = code;

        if (parameters.IsEmpty)
        {
            Parameters = NoParameters;
            return;
        }

        var values = new Dictionary<string, string>(parameters.Length, StringComparer.Ordinal);
        foreach (var (name, value) in parameters)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(name, nameof(parameters));
            values[name] = value ?? string.Empty;
        }

        Parameters = values.AsReadOnly();
    }

    private Error()
    {
        Code = string.Empty;
        Parameters = NoParameters;
    }

    /// <summary>Catalog key, e.g. "SK.Money.Negative".</summary>
    public string Code { get; }

    /// <summary>Values that replace {placeholders} in the catalog message.</summary>
    public IReadOnlyDictionary<string, string> Parameters { get; }

    /// <summary>The input field this error belongs to (validation only), e.g. "price.amount".</summary>
    public string? Field { get; private init; }

    /// <summary>Returns a copy of this error attached to an input field.</summary>
    public Error ForField(string field)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(field);
        return this with { Field = field };
    }

    public virtual bool Equals(Error? other)
    {
        if (other is null)
        {
            return false;
        }

        if (ReferenceEquals(this, other))
        {
            return true;
        }

        return EqualityContract == other.EqualityContract
            && string.Equals(Code, other.Code, StringComparison.Ordinal)
            && string.Equals(Field, other.Field, StringComparison.Ordinal)
            && Parameters.Count == other.Parameters.Count
            && Parameters.All(p =>
                other.Parameters.TryGetValue(p.Key, out var value)
                && string.Equals(value, p.Value, StringComparison.Ordinal));
    }

    public override int GetHashCode()
    {
        var hash = new HashCode();
        hash.Add(EqualityContract);
        hash.Add(Code);
        hash.Add(Field);
        foreach (var parameter in Parameters.OrderBy(p => p.Key, StringComparer.Ordinal))
        {
            hash.Add(parameter.Key);
            hash.Add(parameter.Value);
        }

        return hash.ToHashCode();
    }
}
