using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using SouqSharm.Api.Shared.Platform;
using SouqSharm.Identity.Application.Registration.RegisterIndividual;
using SouqSharm.Identity.Application.Registration.RegisterStore;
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

    /// <summary>Create a store account with its first activity (Draft until an admin verifies it).</summary>
    [HttpPost("store")]
    [ProducesResponseType<RegisterStoreResponse>(StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    [ProducesResponseType(StatusCodes.Status429TooManyRequests)]
    public async Task<IActionResult> RegisterStore(
        RegisterStoreCommand command,
        [FromServices] ICommandHandler<RegisterStoreCommand, RegisterStoreResponse> handler,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(handler);
        var result = await handler.HandleAsync(command, cancellationToken);
        return FromResult(result, response => Created($"/api/identity/stores/{response.StoreNumber}", response));
    }
}
