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
    [EndpointSummary("Send an email verification code.")]
    [EndpointDescription("Who: any signed-in account with an unconfirmed email. Sends a one-time code to the email stored on the account (the client cannot choose the address). 409 when the email is already verified; rate limited (429).")]
    [HttpPost("email/send")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    [ProducesResponseType(StatusCodes.Status429TooManyRequests)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> SendEmailCode([FromServices] ICommandHandler<SendEmailVerificationCommand> handler, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(handler);
        return FromResult(await handler.HandleAsync(new SendEmailVerificationCommand(CurrentUserId), ct));
    }

    [EndpointSummary("Confirm the email with the received code.")]
    [EndpointDescription("Who: any signed-in account. Marks the email as confirmed when the code is valid (400 otherwise). Refresh the tokens afterwards to get \"verified\": true, which checkout and booking need; a merchant with an email must have it confirmed before the team can link it to a store. Body example: {\"code\":\"123456\"}.")]
    [HttpPost("email/confirm")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status429TooManyRequests)]
    public async Task<IActionResult> ConfirmEmail(CodeRequest request, [FromServices] ICommandHandler<ConfirmEmailCommand> handler, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(handler);
        return FromResult(await handler.HandleAsync(new ConfirmEmailCommand(CurrentUserId, request?.Code), ct));
    }
}
