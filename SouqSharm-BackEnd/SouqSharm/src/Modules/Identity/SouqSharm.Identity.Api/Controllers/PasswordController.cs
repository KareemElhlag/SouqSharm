using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using SouqSharm.Api.Shared.Platform;
using SouqSharm.Identity.Api.Security;
using SouqSharm.Identity.Application.Passwords;
using SouqSharm.SharedKernel.Messaging;

namespace SouqSharm.Identity.Api.Controllers;

/// <summary>Forgot / reset (by code to email or phone) and change (signed in). Details: docs/build/09-otp-and-passwords.md.</summary>
[Route("api/identity/password")]
[EnableRateLimiting(RateLimitPolicies.Strict)]
[RequestSizeLimit(4 * 1024)]
public sealed class PasswordController : IdentityControllerBase
{
    /// <summary>Always 202 with the same body — never tells whether the account exists.</summary>
    [EndpointSummary("Request a password reset code.")]
    [EndpointDescription("Who: anyone (anonymous). Sends a reset code by email or SMS when the account exists. Always answers 202 with the same body, so it never reveals whether an account exists. Body example: {\"identifier\":\"owner@shop.com\"}.")]
    [HttpPost("forgot")]
    [AllowAnonymous]
    [ProducesResponseType(StatusCodes.Status202Accepted)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status429TooManyRequests)]
    public async Task<IActionResult> Forgot(ForgotPasswordCommand command, [FromServices] ICommandHandler<ForgotPasswordCommand> handler, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(handler);
        await handler.HandleAsync(command, ct);
        return Accepted(new { sent = "If an account exists for this email or phone, a code has been sent." });
    }

    /// <summary>Code + new password. Every session of the account ends; sign in again with the new password.</summary>
    [EndpointSummary("Reset the password with the received code.")]
    [EndpointDescription("Who: anyone holding a valid reset code. Sets the new password (password policy applies) and ends every session of the account; the user signs in again. Invalid or expired code answers 400.")]
    [HttpPost("reset")]
    [AllowAnonymous]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status429TooManyRequests)]
    public async Task<IActionResult> Reset(ResetPasswordCommand command, [FromServices] ICommandHandler<ResetPasswordCommand> handler, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(handler);
        var result = await handler.HandleAsync(command, ct);
        if (result.IsSuccess)
        {
            AuthCookies.Clear(Response);
        }

        return FromResult(result);
    }

    /// <summary>Current + new password. This device stays signed in; all other devices are signed out.</summary>
    [EndpointSummary("Change the password of the signed-in account.")]
    [EndpointDescription("Who: any signed-in account. Needs the current password and a new one that meets the password policy. This device stays signed in; every other device is signed out.")]
    [HttpPost("change")]
    [Authorize]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status429TooManyRequests)]
    public async Task<IActionResult> Change(ChangePasswordCommand command, [FromServices] ICommandHandler<ChangePasswordCommand> handler, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(handler);
        return FromResult(await handler.HandleAsync(command with { UserId = CurrentUserId, SessionId = CurrentSessionId }, ct));
    }
}
