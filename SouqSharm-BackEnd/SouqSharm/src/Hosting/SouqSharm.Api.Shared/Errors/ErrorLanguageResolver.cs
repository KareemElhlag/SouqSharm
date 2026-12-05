using Microsoft.AspNetCore.Localization;
using SouqSharm.SharedKernel.Abstractions;
using SouqSharm.SharedKernel.Primitives;

namespace SouqSharm.Api.Shared.Errors;

/// <summary>
/// Picks the language of error messages:
/// 1) signed-in user's preferred language, 2) request culture chosen by the localization middleware
/// (query ?culture= / cookie / Accept-Language), 3) Accept-Language parsed directly (when the error
/// happens before that middleware ran), 4) English. Only languages in <see cref="ISupportedLanguages"/> are picked.
/// </summary>
internal static class ErrorLanguageResolver
{
    public static LanguageCode Resolve(HttpContext context)
    {
        var languages = context.RequestServices.GetService<ISupportedLanguages>() ?? SupportedLanguages.Default;
        var user = context.RequestServices.GetService<ICurrentUser>();
        if (user is { IsAuthenticated: true } && languages.IsSupported(user.PreferredLanguage))
        {
            return user.PreferredLanguage;
        }

        var requestCulture = context.Features.Get<IRequestCultureFeature>();
        if (requestCulture is not null
            && LanguageCodeExtensions.TryParseIsoCode(requestCulture.RequestCulture.UICulture.TwoLetterISOLanguageName, out var fromCulture)
            && languages.IsSupported(fromCulture))
        {
            return fromCulture;
        }

        foreach (var value in context.Request.GetTypedHeaders().AcceptLanguage.OrderByDescending(v => v.Quality ?? 1.0))
        {
            var tag = value.Value.Value;
            if (!string.IsNullOrWhiteSpace(tag)
                && LanguageCodeExtensions.TryParseIsoCode(tag.Split('-', 2)[0], out var fromHeader)
                && languages.IsSupported(fromHeader))
            {
                return fromHeader;
            }
        }

        return LanguageCode.English;
    }
}
