using System.Net;
using SouqSharm.SharedKernel.Primitives;

namespace SouqSharm.SharedServices.NotificationCenter.Application.Templates;

/// <summary>The one HTML layout for template emails: right-to-left for Arabic, every text HTML-encoded.</summary>
public static class EmailLayout
{
    public static string Html(LanguageCode language, string title, string body)
    {
        var direction = language == LanguageCode.Arabic ? "rtl" : "ltr";
        return $"""
            <!DOCTYPE html>
            <html lang="{language.ToIsoCode()}" dir="{direction}">
            <body style="font-family:Arial,Tahoma,sans-serif;color:#1f2937;max-width:520px;margin:auto;padding:24px">
            <h2 style="margin-top:0">{WebUtility.HtmlEncode(title)}</h2>
            <p>{WebUtility.HtmlEncode(body)}</p>
            <p style="color:#6b7280;font-size:12px">SouqSharm</p>
            </body>
            </html>
            """;
    }
}
