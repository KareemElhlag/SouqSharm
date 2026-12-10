using SouqSharm.SharedKernel.Errors;
using SouqSharm.SharedKernel.Results;

namespace SouqSharm.SharedKernel.Paging;

/// <summary>
/// Free-text search input for admin and public lists: trimmed, at most <see cref="MaxLength"/> characters, empty means no
/// filter. <see cref="ContainsPattern"/> escapes LIKE wildcards so a "%" typed by a user is matched literally.
/// </summary>
public static class SearchText
{
    public const int MaxLength = 100;

    public static string? Normalize(string? text)
    {
        var value = text?.Trim();
        if (string.IsNullOrEmpty(value))
        {
            return null;
        }

        return value.Length > MaxLength ? value[..MaxLength] : value;
    }

    /// <summary>"%text%" with \, % and _ escaped (default LIKE escape character).</summary>
    public static string ContainsPattern(string normalized)
    {
        ArgumentNullException.ThrowIfNull(normalized);
        return "%" + normalized
            .Replace("\\", "\\\\", StringComparison.Ordinal)
            .Replace("%", "\\%", StringComparison.Ordinal)
            .Replace("_", "\\_", StringComparison.Ordinal) + "%";
    }
}

/// <summary>Shared answers for list filters.</summary>
public static class ListFilters
{
    /// <summary>400 VAL.Invalid on <paramref name="field"/>: a filter value the list does not know (e.g. an unknown status).</summary>
    public static Error Invalid(string field) => new Error(SharedKernelErrorCodes.Validation.Invalid).ForField(field);

    /// <summary>Parses an enum filter (case-insensitive); null/empty means no filter.</summary>
    public static Result<TEnum?> ParseEnum<TEnum>(string? value, string field)
        where TEnum : struct, System.Enum
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return Result.Success<TEnum?>(null);
        }

        return System.Enum.TryParse<TEnum>(value.Trim(), ignoreCase: true, out var parsed) && System.Enum.IsDefined(parsed)
            ? Result.Success<TEnum?>(parsed)
            : Result.Failure<TEnum?>(Invalid(field));
    }
}
