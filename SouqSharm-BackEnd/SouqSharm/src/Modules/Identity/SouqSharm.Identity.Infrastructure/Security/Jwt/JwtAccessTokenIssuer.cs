using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using SouqSharm.Identity.Application.Abstractions;
using SouqSharm.Identity.Application.Auth.Common;
using SouqSharm.Identity.Domain.Merchants;
using SouqSharm.Identity.Domain.Sessions;
using SouqSharm.Identity.Domain.Staff;
using SouqSharm.Identity.Domain.Stores;
using SouqSharm.Identity.Domain.Users;
using SouqSharm.SharedKernel.Abstractions;
using SouqSharm.SharedKernel.Primitives;

namespace SouqSharm.Identity.Infrastructure.Security.Jwt;

/// <summary>
/// Access tokens per RFC 9068 (JWT profile for OAuth access tokens): header typ "at+jwt", alg ES256, kid;
/// claims iss, aud, sub, sid, jti, iat, nbf, exp, auth_time, amr + SouqSharm claims (account type, store number,
/// verified, language). No personal data (email/phone) in the token: it is readable by anyone who holds it.
/// </summary>
internal sealed class JwtAccessTokenIssuer(JwtKeyRing keys, AuthSettings settings) : IAccessTokenIssuer
{
    private static readonly JsonWebTokenHandler Handler = new();
    private static readonly string[] PasswordMethod = ["pwd"];

    public IssuedAccessToken Issue(User user, UserSession session, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(user);
        ArgumentNullException.ThrowIfNull(session);

        var tokenId = Guid.CreateVersion7().ToString("N");
        var expires = now + settings.AccessTokenLifetime;

        var claims = new Dictionary<string, object>
        {
            [SouqClaimTypes.Subject] = user.Id.Value.ToString(),
            [SouqClaimTypes.SessionId] = session.Id.Value.ToString(),
            [SouqClaimTypes.TokenId] = tokenId,
            [SouqClaimTypes.AuthenticationTime] = session.AuthenticatedAtUtc.ToUnixTimeSeconds(),
            [SouqClaimTypes.AuthenticationMethods] = PasswordMethod,
            [SouqClaimTypes.AccountType] = user switch
            {
                Store => SouqClaimTypes.AccountTypeStore,
                StaffMember => SouqClaimTypes.AccountTypeStaff,
                Merchant => SouqClaimTypes.AccountTypeMerchant,
                _ => SouqClaimTypes.AccountTypeIndividual,
            },
            [SouqClaimTypes.Verified] = user.IsVerified,
            [SouqClaimTypes.Language] = user.PreferredLanguage.ToIsoCode(),
        };

        if (user is Store store)
        {
            claims[SouqClaimTypes.StoreNumber] = store.StoreNumber.Value;
        }

        var token = Handler.CreateToken(new SecurityTokenDescriptor
        {
            Issuer = settings.Issuer,
            Audience = settings.Audience,
            IssuedAt = now.UtcDateTime,
            NotBefore = now.UtcDateTime,
            Expires = expires.UtcDateTime,
            TokenType = "at+jwt",
            Claims = claims,
            SigningCredentials = new SigningCredentials(keys.SigningKey, JwtKeyRing.Algorithm),
        });

        return new IssuedAccessToken(token, tokenId, expires);
    }
}
