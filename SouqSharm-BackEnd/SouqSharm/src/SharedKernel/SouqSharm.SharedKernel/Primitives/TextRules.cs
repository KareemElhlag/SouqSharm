using System.Globalization;

namespace SouqSharm.SharedKernel.Primitives;

/// <summary>
/// Rules for free text that other people will see (names, titles).
/// Blocks invisible and direction-changing characters (e.g. U+202E RIGHT-TO-LEFT OVERRIDE, zero-width spaces)
/// used to disguise names or reverse displayed text. Arabic, Russian, emoji and normal punctuation are allowed.
/// </summary>
public static class TextRules
{
    public static bool HasUnsafeCharacters(string? text)
    {
        if (string.IsNullOrEmpty(text))
        {
            return false;
        }

        foreach (var character in text)
        {
            var category = char.GetUnicodeCategory(character);
            if (category is UnicodeCategory.Control
                or UnicodeCategory.Format
                or UnicodeCategory.LineSeparator
                or UnicodeCategory.ParagraphSeparator
                or UnicodeCategory.PrivateUse
                or UnicodeCategory.OtherNotAssigned)
            {
                // Zero-width joiner is Format but needed for some emoji sequences; still blocked for names on purpose.
                return true;
            }
        }

        return false;
    }
}
