using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.Tokens;
using SouqSharm.Api.Shared.Security;
using SouqSharm.Identity.Application.Abstractions;
using SouqSharm.Identity.Application.Auth.Common;
using SouqSharm.Identity.Domain.Sessions;
using SouqSharm.Identity.Domain.Users;
using SouqSharm.Identity.Infrastructure.Security.Jwt;
using SouqSharm.SharedKernel.Abstractions;

namespace SouqSharm.Identity.Api.Security;

/// <summary>
/// How every request is authenticated: the Bearer header (mobile), the access cookie (web), or — only under the
/// notifications hub path, where a browser WebSocket cannot send a header — the access_token query value
/// (HubAccessToken), then strict JWT checks
/// (ES256 only, typ at+jwt, our kid, issuer, audience, lifetime with 30 s skew, signature required), then the session
/// must still be active (logout/revoke are immediate).
/// </summary>
internal static class JwtAuthenticationSetup
{
    public static IServiceCollection AddSouqJwtAuthentication(this IServiceCollection services)
    {
        services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer();

        services.AddOptions<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme)
            .Configure<JwtKeyRing, AuthSettings>((options, keys, settings) =>
            {
                options.MapInboundClaims = false;
                options.RequireHttpsMetadata = true;
                options.SaveToken = false;
                options.TokenValidationParameters = new TokenValidationParameters
                {
                    ValidIssuer = settings.Issuer,
                    ValidAudience = settings.Audience,
                    ValidAlgorithms = [JwtKeyRing.Algorithm],
                    ValidTypes = ["at+jwt"],
                    IssuerSigningKeyResolver = (_, _, kid, _) => keys.Find(kid) is { } key ? [key] : [],
                    ValidateIssuer = true,
                    ValidateAudience = true,
                    ValidateLifetime = true,
                    ValidateIssuerSigningKey = true,
                    RequireSignedTokens = true,
                    RequireExpirationTime = true,
                    ClockSkew = TimeSpan.FromSeconds(30),
                    NameClaimType = SouqClaimTypes.Subject,
                };
                options.Events = new JwtBearerEvents
                {
                    OnMessageReceived = ReadToken,
                    OnTokenValidated = EnsureSessionIsActive,
                };
            });

        services.AddAuthorizationBuilder()
            .AddPolicy(AuthPolicies.Individual, p => p.RequireClaim(SouqClaimTypes.AccountType, SouqClaimTypes.AccountTypeIndividual))
            .AddPolicy(AuthPolicies.Merchant, p => p.RequireClaim(SouqClaimTypes.AccountType, SouqClaimTypes.AccountTypeMerchant))
            .AddPolicy(AuthPolicies.Verified, p => p.RequireClaim(SouqClaimTypes.Verified, "true"))
            .AddPolicy(AuthPolicies.Staff, p => p.RequireClaim(SouqClaimTypes.AccountType, SouqClaimTypes.AccountTypeStaff));

        // One policy per staff permission: the staff claim first (no lookup for other accounts), then the live check.
        var authorization = services.AddAuthorizationBuilder();
        foreach (var permission in StaffPermissions.All)
        {
            authorization.AddPolicy(RequirePermissionAttribute.PolicyFor(permission), p => p
                .RequireClaim(SouqClaimTypes.AccountType, SouqClaimTypes.AccountTypeStaff)
                .AddRequirements(new StaffPermissionRequirement(permission)));
        }

        services.AddScoped<IAuthorizationHandler, StaffPermissionHandler>();
        return services;
    }

    private static Task ReadToken(MessageReceivedContext context)
    {
        // A Bearer header always wins (mobile, server-to-server).
        if (!string.IsNullOrEmpty(context.Request.Headers.Authorization))
        {
            return Task.CompletedTask;
        }

        // SignalR in a browser: the WebSocket cannot carry a header, so the hub path alone may carry the
        // token in the query string. It is validated exactly like a Bearer token (session included), and
        // HubAccessToken refuses every other path, so the REST API never accepts a query token.
        if (HubAccessToken.Read(context.Request) is { } hubToken)
        {
            context.Token = hubToken;
            return Task.CompletedTask;
        }

        if (context.Request.Cookies.TryGetValue(AuthCookies.AccessToken, out var token)
            && !string.IsNullOrEmpty(token))
        {
            context.Token = token;
            context.HttpContext.Items[AuthCookies.AuthenticatedByCookieItem] = true;
        }

        return Task.CompletedTask;
    }

    private static async Task EnsureSessionIsActive(TokenValidatedContext context)
    {
        var principal = context.Principal;
        if (!Guid.TryParse(principal?.FindFirst(SouqClaimTypes.SessionId)?.Value, out var sessionId)
            || !Guid.TryParse(principal?.FindFirst(SouqClaimTypes.Subject)?.Value, out var userId))
        {
            context.Fail("The token has no session.");
            return;
        }

        var validator = context.HttpContext.RequestServices.GetRequiredService<ISessionValidator>();
        if (!await validator.IsActiveAsync(new SessionId(sessionId), new UserId(userId), context.HttpContext.RequestAborted))
        {
            context.Fail("The session has ended.");
        }
    }
}
