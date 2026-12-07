using System.Globalization;
using SouqSharm.SharedKernel.Results;

namespace SouqSharm.Api.Platform;

/// <summary>Platform admin error codes. Every key here must exist in <c>Platform/Errors/Platform.errors.json</c>.</summary>
public static class PlatformErrorCodes
{
    public static class Settings
    {
        public const string WhatsAppInvalid = "PLT.Settings.WhatsAppInvalid";
        public const string LanguagesInvalid = "PLT.Settings.LanguagesInvalid";
        public const string TemplateInvalid = "PLT.Settings.TemplateInvalid";
        public const string ResetUnknown = "PLT.Settings.ResetUnknown";
    }
}

internal static class PlatformErrors
{
    public static Error WhatsAppInvalid => new Error(PlatformErrorCodes.Settings.WhatsAppInvalid).ForField("whatsAppNumber");

    public static Error LanguagesInvalid(IEnumerable<string> supported) =>
        new Error(PlatformErrorCodes.Settings.LanguagesInvalid, ("supported", string.Join(", ", supported))).ForField("languages");

    public static Error TemplateInvalid(string field, IEnumerable<string> placeholders, int max) =>
        new Error(
            PlatformErrorCodes.Settings.TemplateInvalid,
            ("placeholders", string.Join(" ", placeholders)),
            ("max", max.ToString(CultureInfo.InvariantCulture))).ForField(field);

    public static Error ResetUnknown(IEnumerable<string> keys) =>
        new Error(PlatformErrorCodes.Settings.ResetUnknown, ("keys", string.Join(", ", keys))).ForField("reset");
}
