using System.Globalization;
using System.Text.RegularExpressions;
using FluentValidation.Results;
using SouqSharm.SharedKernel.Errors;
using SouqSharm.SharedKernel.Results;
using Codes = SouqSharm.SharedKernel.Errors.SharedKernelErrorCodes.Validation;

namespace SouqSharm.Api.Shared.Validation;

/// <summary>
/// Translates a FluentValidation failure into a catalog <see cref="Error"/>:
/// built-in rules map to VAL.* keys with their parameters; a rule using
/// <c>.WithErrorCode(SomeModuleErrorCodes.X)</c> keeps that catalog key and its message parameters; anything else is VAL.Invalid.
/// FluentValidation's own messages are never sent to clients.
/// </summary>
internal static partial class ValidationFailureMapper
{
    public static Error ToError(ValidationFailure failure)
    {
        ArgumentNullException.ThrowIfNull(failure);

        var values = failure.FormattedMessagePlaceholderValues;
        var error = failure.ErrorCode switch
        {
            "NotEmptyValidator" or "NotNullValidator" => new Error(Codes.Required),
            "MaximumLengthValidator" => new Error(Codes.MaxLength, ("max", Value(values, "MaxLength"))),
            "MinimumLengthValidator" => new Error(Codes.MinLength, ("min", Value(values, "MinLength"))),
            "LengthValidator" or "ExactLengthValidator" => new Error(
                Codes.Length, ("min", Value(values, "MinLength")), ("max", Value(values, "MaxLength"))),
            "EmailValidator" => new Error(Codes.Email),
            "InclusiveBetweenValidator" or "ExclusiveBetweenValidator" => new Error(
                Codes.Range, ("from", Value(values, "From")), ("to", Value(values, "To"))),
            "GreaterThanValidator" => new Error(Codes.GreaterThan, ("value", Value(values, "ComparisonValue"))),
            "GreaterThanOrEqualValidator" => new Error(Codes.GreaterThanOrEqual, ("value", Value(values, "ComparisonValue"))),
            "LessThanValidator" => new Error(Codes.LessThan, ("value", Value(values, "ComparisonValue"))),
            "LessThanOrEqualValidator" => new Error(Codes.LessThanOrEqual, ("value", Value(values, "ComparisonValue"))),
            "RegularExpressionValidator" => new Error(Codes.Format),
            var code when !string.IsNullOrEmpty(code) && CatalogKey().IsMatch(code) => new Error(code, CatalogParameters(failure)),
            _ => new Error(Codes.Invalid),
        };

        var field = ToFieldPath(failure.PropertyName);
        return field.Length == 0 ? error : error.ForField(field);
    }

    /// <summary>"Price.Amount" → "price.amount", "Items[0].Name" → "items[0].name" (matches JSON casing).</summary>
    internal static string ToFieldPath(string? propertyName)
    {
        if (string.IsNullOrWhiteSpace(propertyName))
        {
            return string.Empty;
        }

        return string.Join('.', propertyName
            .Split('.')
            .Select(segment => segment.Length == 0 ? segment : char.ToLowerInvariant(segment[0]) + segment[1..]));
    }

    /// <summary>
    /// Message parameters for a catalog code set with <c>WithErrorCode</c>: the rule's own placeholders under the
    /// catalog names (a length rule's MaxLength is the catalog's {max}, a range's To is also {max}), plus any
    /// parameters the validator attached with <c>WithState</c> as a string dictionary (e.g. the unknown permission).
    /// </summary>
    private static (string Name, string Value)[] CatalogParameters(ValidationFailure failure)
    {
        var parameters = new Dictionary<string, string>(StringComparer.Ordinal);
        var values = failure.FormattedMessagePlaceholderValues;
        void Copy(string placeholder, params string[] names)
        {
            if (values is not null && values.TryGetValue(placeholder, out var value))
            {
                foreach (var name in names)
                {
                    parameters[name] = Convert.ToString(value, CultureInfo.InvariantCulture) ?? string.Empty;
                }
            }
        }

        Copy("MaxLength", "max");
        Copy("MinLength", "min");
        Copy("From", "from");
        Copy("To", "to", "max");
        Copy("ComparisonValue", "value");
        if (failure.CustomState is IReadOnlyDictionary<string, string> custom)
        {
            foreach (var (name, value) in custom)
            {
                parameters[name] = value;
            }
        }

        return [.. parameters.Select(pair => (pair.Key, pair.Value))];
    }

    private static string Value(Dictionary<string, object>? values, string key) =>
        values is not null && values.TryGetValue(key, out var value)
            ? Convert.ToString(value, CultureInfo.InvariantCulture) ?? string.Empty
            : string.Empty;

    [GeneratedRegex(@"^[A-Z]{2,5}(\.[A-Z][A-Za-z0-9]*){1,2}$")]
    private static partial Regex CatalogKey();
}
