using System.Globalization;
using System.Text;
using SouqSharm.SharedKernel.Primitives;

namespace SouqSharm.Identity.Domain.Stores;

/// <summary>
/// Store names customers could mistake for the platform or its staff ("SouqSharm Official", "الإدارة", "Support").
/// Checked in every language of the name, ignoring case, spaces, punctuation, diacritics and Arabic letter variants.
/// Admin review stays the final check; this blocks the obvious cases at the door.
/// </summary>
public static class StoreNamePolicy
{
    // Matched anywhere in the name with spaces/punctuation removed ("Souq-Sharm Shop" → "souqsharmshop").
    private static readonly string[] BrandFragments =
    [
        "souqsharm", "souksharm", "سوقشرم", "سوقشارم", "сукшарм", "сукшар",
        "الدعمالفني", "خدمهالعملاء",
    ];

    // Matched as whole words only, so "Badminton Club" is fine but "Admin Shop" is not.
    private static readonly HashSet<string> ReservedWords = new(StringComparer.Ordinal)
    {
        "admin", "administrator", "administration", "moderator", "support", "helpdesk", "official", "staff",
        "اداره", "مشرف", "مشرفين", "رسمي", "الدعم",
        "администратор", "администрация", "модератор", "поддержка",
    };

    public static bool IsReserved(LocalizedText name)
    {
        ArgumentNullException.ThrowIfNull(name);
        return name.Values.Values.Any(IsReserved);
    }

    private static bool IsReserved(string text)
    {
        var squashed = Normalize(text);
        if (BrandFragments.Any(fragment => squashed.Contains(fragment, StringComparison.Ordinal)))
        {
            return true;
        }

        foreach (var word in text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries).Select(Normalize).Where(w => w.Length > 0))
        {
            // Arabic definite article: "الإدارة" is "إدارة".
            var bare = word.StartsWith("ال", StringComparison.Ordinal) && word.Length > 3 ? word[2..] : word;
            if (ReservedWords.Contains(word) || ReservedWords.Contains(bare) || word.StartsWith("официальн", StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Lower case, letters and digits only, Arabic alef/ta-marbuta/ya variants unified, diacritics removed.</summary>
    internal static string Normalize(string text)
    {
        var builder = new StringBuilder(text.Length);
        foreach (var character in text.Normalize(NormalizationForm.FormD))
        {
            var category = CharUnicodeInfo.GetUnicodeCategory(character);
            if (category == UnicodeCategory.NonSpacingMark || !char.IsLetterOrDigit(character))
            {
                continue;
            }

            builder.Append(character switch
            {
                'أ' or 'إ' or 'آ' or 'ٱ' => 'ا',
                'ة' => 'ه',
                'ى' => 'ي',
                _ => char.ToLowerInvariant(character),
            });
        }

        return builder.ToString();
    }
}
