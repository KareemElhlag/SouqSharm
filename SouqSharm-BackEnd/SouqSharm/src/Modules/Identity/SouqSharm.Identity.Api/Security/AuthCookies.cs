using System.Security.Cryptography;
using Microsoft.AspNetCore.Http;
using SouqSharm.Identity.Application.Auth.Common;

namespace SouqSharm.Identity.Api.Security;

/// <summary>
/// Web clients never see tokens in JavaScript:
/// <list type="bullet">
/// <item><c>__Host-ss_at</c> — access token. HttpOnly, Secure, SameSite=Strict, Path=/ (the __Host- prefix makes the
/// browser refuse it unless it is exactly that: no Domain, Secure, Path=/).</item>
/// <item><c>__Secure-ss_rt</c> — refresh token. HttpOnly, Secure, SameSite=Strict, sent only to /api/identity/auth.</item>
/// <item><c>__Host-ss_csrf</c> — CSRF token, readable by the page; it sends it back in the X-CSRF-Token header
/// (double submit). Another site can make the browser send cookies but cannot read this one.</item>
/// </list>
/// </summary>
public static class AuthCookies
{
    public const string AccessToken = "__Host-ss_at";
    public const string RefreshToken = "__Secure-ss_rt";
    public const string Csrf = "__Host-ss_csrf";
    public const string CsrfHeader = "X-CSRF-Token";
    public const string RefreshPath = "/api/identity/auth";

    /// <summary>Set when the access token of this request came from the cookie (CSRF check applies).</summary>
    public const string AuthenticatedByCookieItem = "souqsharm.auth.cookie";

    public static void Write(HttpResponse response, AuthResult result)
    {
        ArgumentNullException.ThrowIfNull(response);
        ArgumentNullException.ThrowIfNull(result);

        response.Cookies.Append(AccessToken, result.AccessToken, Options("/", httpOnly: true, result.AccessTokenExpiresAtUtc));
        response.Cookies.Append(RefreshToken, result.RefreshToken, Options(RefreshPath, httpOnly: true, result.RefreshTokenExpiresAtUtc));
        response.Cookies.Append(Csrf, NewCsrfToken(), Options("/", httpOnly: false, result.RefreshTokenExpiresAtUtc));
        response.Headers.CacheControl = "no-store";
    }

    public static void Clear(HttpResponse response)
    {
        ArgumentNullException.ThrowIfNull(response);

        response.Cookies.Delete(AccessToken, Options("/", httpOnly: true, null));
        response.Cookies.Delete(RefreshToken, Options(RefreshPath, httpOnly: true, null));
        response.Cookies.Delete(Csrf, Options("/", httpOnly: false, null));
    }

    public static string? ReadRefreshToken(HttpRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        return request.Cookies.TryGetValue(RefreshToken, out var value) && !string.IsNullOrWhiteSpace(value) ? value : null;
    }

    /// <summary>True when the request carries one of our auth cookies and no Authorization header (cookie-based call).</summary>
    public static bool IsCookieAuthenticated(HttpRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        return !request.Headers.Authorization.Any()
            && (request.Cookies.ContainsKey(AccessToken) || request.Cookies.ContainsKey(RefreshToken));
    }

    /// <summary>Constant-time comparison of the CSRF header with the CSRF cookie.</summary>
    public static bool HasValidCsrfToken(HttpRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);

        var header = request.Headers[CsrfHeader].ToString();
        if (string.IsNullOrEmpty(header) || !request.Cookies.TryGetValue(Csrf, out var cookie) || string.IsNullOrEmpty(cookie))
        {
            return false;
        }

        return CryptographicOperations.FixedTimeEquals(
            System.Text.Encoding.UTF8.GetBytes(header),
            System.Text.Encoding.UTF8.GetBytes(cookie));
    }

    private static string NewCsrfToken() =>
        Convert.ToBase64String(RandomNumberGenerator.GetBytes(32)).TrimEnd('=').Replace('+', '-').Replace('/', '_');

    private static CookieOptions Options(string path, bool httpOnly, DateTimeOffset? expires) => new()
    {
        HttpOnly = httpOnly,
        Secure = true,
        SameSite = SameSiteMode.Strict,
        Path = path,
        Expires = expires,
        IsEssential = true,
    };
}
