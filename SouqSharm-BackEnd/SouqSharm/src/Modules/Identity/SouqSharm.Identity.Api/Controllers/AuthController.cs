using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.AspNetCore.RateLimiting;
using SouqSharm.Api.Shared.Platform;
using SouqSharm.Identity.Api.Contracts;
using SouqSharm.Identity.Api.Security;
using SouqSharm.Identity.Application.Auth.Common;
using SouqSharm.Identity.Application.Auth.Login;
using SouqSharm.Identity.Application.Auth.Logout;
using SouqSharm.Identity.Application.Auth.Refresh;
using SouqSharm.Identity.Domain.Sessions;
using SouqSharm.SharedKernel.Messaging;

namespace SouqSharm.Identity.Api.Controllers;

/// <summary>Sign in, keep the session alive (refresh), sign out. Details: docs/build/08-authentication.md.</summary>
[Route("api/identity/auth")]
[RequestSizeLimit(8 * 1024)]
public sealed class AuthController : IdentityControllerBase
{
    /// <summary>Email or phone + password. Web: tokens go to HttpOnly cookies. Mobile: tokens in the body.</summary>
    [HttpPost("login")]
    [AllowAnonymous]
    [EnableRateLimiting(RateLimitPolicies.Strict)]
    [ProducesResponseType<AuthResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status429TooManyRequests)]
    public async Task<IActionResult> Login(
        LoginCommand command,
        [FromServices] ICommandHandler<LoginCommand, AuthResult> handler,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(handler);

        var result = await handler.HandleAsync(command with { Device = CurrentDevice }, cancellationToken);
        return FromResult(result, Tokens);
    }

    /// <summary>
    /// New token pair; the presented refresh token stops working. Mobile sends {"refreshToken": "…"};
    /// web sends no body (refresh cookie) plus the X-CSRF-Token header.
    /// </summary>
    [HttpPost("refresh")]
    [AllowAnonymous]
    [ProducesResponseType<AuthResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Refresh(
        [FromBody(EmptyBodyBehavior = EmptyBodyBehavior.Allow)] RefreshTokensCommand? command,
        [FromServices] ICommandHandler<RefreshTokensCommand, AuthResult> handler,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(handler);

        var fromCookie = string.IsNullOrWhiteSpace(command?.RefreshToken);
        var token = fromCookie ? AuthCookies.ReadRefreshToken(Request) : command!.RefreshToken;
        var result = await handler.HandleAsync(new RefreshTokensCommand(token) { Device = CurrentDevice }, cancellationToken);

        if (result.IsFailure && fromCookie && result.Error.Code != SessionErrors.RefreshTokenAlreadyUsed.Code)
        {
            // The browser's tokens are dead: remove them so the app shows the login page cleanly.
            AuthCookies.Clear(Response);
        }

        return FromResult(result, Tokens);
    }

    /// <summary>End this session (this device). Its access and refresh tokens stop working immediately.</summary>
    [HttpPost("logout")]
    [Authorize]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> Logout(
        [FromServices] ICommandHandler<EndSessionCommand> handler,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(handler);

        var result = await handler.HandleAsync(new EndSessionCommand(CurrentUserId, CurrentSessionId, SessionRevokeReason.Logout), cancellationToken);
        AuthCookies.Clear(Response);
        return FromResult(result);
    }

    /// <summary>End every session of the account (all devices), e.g. after losing a phone.</summary>
    [HttpPost("logout-all")]
    [Authorize]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> LogoutAll(
        [FromServices] ICommandHandler<EndAllSessionsCommand> handler,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(handler);

        var result = await handler.HandleAsync(new EndAllSessionsCommand(CurrentUserId), cancellationToken);
        AuthCookies.Clear(Response);
        return FromResult(result);
    }

    private IActionResult Tokens(AuthResult result)
    {
        if (result.ClientType == ClientType.Web)
        {
            AuthCookies.Write(Response, result);
        }

        Response.Headers.CacheControl = "no-store";
        return Ok(AuthResponse.From(result));
    }
}
