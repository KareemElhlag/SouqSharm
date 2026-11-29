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
    [HttpPost("forgot")]
    [AllowAnonymous]
    [ProducesResponseType(StatusCodes.Status202Accepted)]
    public async Task<IActionResult> Forgot(ForgotPasswordCommand command, [FromServices] ICommandHandler<ForgotPasswordCommand> handler, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(handler);
        await handler.HandleAsync(command, ct);
        return Accepted(new { sent = "If an account exists for this email or phone, a code has been sent." });
    }

    /// <summary>Code + new password. Every session of the account ends; sign in again with the new password.</summary>
    [HttpPost("reset")]
    [AllowAnonymous]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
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
    [HttpPost("change")]
    [Authorize]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> Change(ChangePasswordCommand command, [FromServices] ICommandHandler<ChangePasswordCommand> handler, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(handler);
        return FromResult(await handler.HandleAsync(command with { UserId = CurrentUserId, SessionId = CurrentSessionId }, ct));
    }
}
