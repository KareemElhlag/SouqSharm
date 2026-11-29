using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using SouqSharm.Api.Shared.Platform;
using SouqSharm.Identity.Api.Contracts;
using SouqSharm.Identity.Application.Verification;
using SouqSharm.SharedKernel.Messaging;

namespace SouqSharm.Identity.Api.Controllers;

/// <summary>
/// Prove the account's email with a one-time code (sent to the email stored on the account — the client cannot choose
/// where). After confirming, refresh the tokens to get "verified": true.
/// Phone verification is postponed: the phone number is stored account data for now.
/// </summary>
[Route("api/identity/verification")]
[Authorize]
[EnableRateLimiting(RateLimitPolicies.Strict)]
[RequestSizeLimit(1024)]
public sealed class VerificationController : IdentityControllerBase
{
    [HttpPost("email/send")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    [ProducesResponseType(StatusCodes.Status429TooManyRequests)]
    public async Task<IActionResult> SendEmailCode([FromServices] ICommandHandler<SendEmailVerificationCommand> handler, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(handler);
        return FromResult(await handler.HandleAsync(new SendEmailVerificationCommand(CurrentUserId), ct));
    }

    [HttpPost("email/confirm")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> ConfirmEmail(CodeRequest request, [FromServices] ICommandHandler<ConfirmEmailCommand> handler, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(handler);
        return FromResult(await handler.HandleAsync(new ConfirmEmailCommand(CurrentUserId, request?.Code), ct));
    }
}
