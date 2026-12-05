using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using SouqSharm.Api.Shared.Platform;
using SouqSharm.Identity.Application.Registration.RegisterIndividual;
using SouqSharm.Identity.Application.Registration.RegisterMerchant;
using SouqSharm.SharedKernel.Messaging;

namespace SouqSharm.Identity.Api.Controllers;

/// <summary>
/// Account creation. Guards: registration rate limit (per client), 16 KB body, shape validation, then the handler
/// (all checks in docs/build/07-registration.md).
/// </summary>
[Route("api/identity/register")]
[AllowAnonymous]
[EnableRateLimiting(RateLimitPolicies.Registration)]
[RequestSizeLimit(16 * 1024)]
public sealed class RegistrationController : IdentityControllerBase
{
    /// <summary>Create a personal account (buyer, service requester, job seeker).</summary>
    [HttpPost("individual")]
    [ProducesResponseType<RegisterIndividualResponse>(StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    [ProducesResponseType(StatusCodes.Status429TooManyRequests)]
    public async Task<IActionResult> RegisterIndividual(
        RegisterIndividualCommand command,
        [FromServices] ICommandHandler<RegisterIndividualCommand, RegisterIndividualResponse> handler,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(handler);
        var result = await handler.HandleAsync(command, cancellationToken);
        return FromResult(result, response => Created($"/api/identity/users/{response.UserId}", response));
    }

    /// <summary>
    /// Create a merchant account (email or phone, at least one). It can do nothing on the merchant side until the
    /// team links it to a store.
    /// </summary>
    [HttpPost("merchant")]
    [ProducesResponseType<RegisterMerchantResponse>(StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    [ProducesResponseType(StatusCodes.Status429TooManyRequests)]
    public async Task<IActionResult> RegisterMerchant(
        RegisterMerchantCommand command,
        [FromServices] ICommandHandler<RegisterMerchantCommand, RegisterMerchantResponse> handler,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(handler);
        var result = await handler.HandleAsync(command, cancellationToken);
        return FromResult(result, response => Created($"/api/identity/users/{response.UserId}", response));
    }
}
