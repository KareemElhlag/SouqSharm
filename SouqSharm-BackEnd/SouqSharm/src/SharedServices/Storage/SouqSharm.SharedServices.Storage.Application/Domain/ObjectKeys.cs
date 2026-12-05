using System.Globalization;
using System.Text.RegularExpressions;

namespace SouqSharm.SharedServices.Storage.Application.Domain;

/// <summary>
/// Keys look like <c>store-media/2026/12/0197c1d2e3f4…​.webp</c>: purpose, year, month, the object id, the extension of
/// the real type. Nothing from the client goes into a key, and <see cref="IsValid"/> guards every read and delete.
/// </summary>
public static partial class ObjectKeys
{
    public const int MaxLength = 120;

    public static string Create(string purpose, Guid id, string extension, DateTimeOffset now) =>
        string.Create(CultureInfo.InvariantCulture, $"{purpose}/{now.UtcDateTime:yyyy}/{now.UtcDateTime:MM}/{id:N}{extension}");

    public static bool IsValid(string? key) => key is { Length: > 0 and <= MaxLength } && KeyPattern().IsMatch(key);

    [GeneratedRegex(@"^[a-z][a-z0-9-]{1,40}/[0-9]{4}/[0-9]{2}/[0-9a-f]{32}\.[a-z0-9]{2,5}$", RegexOptions.CultureInvariant)]
    private static partial Regex KeyPattern();
}
