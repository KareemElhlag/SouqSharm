using System.Text.Json.Serialization;
using SouqSharm.Identity.Application.Auth.Common;
using SouqSharm.Identity.Domain.Sessions;

namespace SouqSharm.Identity.Api.Contracts;

/// <summary>
/// Login/refresh response. Mobile: tokens in the body (store them in the Keychain/Keystore).
/// Web: tokens only in HttpOnly cookies — the body carries no token at all.
/// </summary>
public sealed record AuthResponse(
    Guid SessionId,
    AccountSummary User,
    DateTimeOffset AccessTokenExpiresAt,
    DateTimeOffset RefreshTokenExpiresAt,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? TokenType,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? AccessToken,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? RefreshToken)
{
    public static AuthResponse From(AuthResult result)
    {
        ArgumentNullException.ThrowIfNull(result);

        var mobile = result.ClientType == ClientType.Mobile;
        return new AuthResponse(
            result.SessionId,
            result.User,
            result.AccessTokenExpiresAtUtc,
            result.RefreshTokenExpiresAtUtc,
            mobile ? "Bearer" : null,
            mobile ? result.AccessToken : null,
            mobile ? result.RefreshToken : null);
    }
}
