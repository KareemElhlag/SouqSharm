using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using SouqSharm.Identity.Api.Security;
using SouqSharm.Identity.Application.Auth.Logout;
using SouqSharm.Identity.Application.Sessions;
using SouqSharm.Identity.Domain.Sessions;
using SouqSharm.SharedKernel.Messaging;

namespace SouqSharm.Identity.Api.Controllers;

/// <summary>"Where am I signed in?" — list the account's active sessions and end any of them.</summary>
[Route("api/identity/sessions")]
[Authorize]
public sealed class SessionsController : IdentityControllerBase
{
    [EndpointSummary("List the account's sessions (devices).")]
    [EndpointDescription("Who: any signed-in account. Every active session with its device information and last use, the current one marked.")]
    [HttpGet]
    [ProducesResponseType<IReadOnlyList<SessionView>>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> List(
        [FromServices] IQueryHandler<ListMySessionsQuery, IReadOnlyList<SessionView>> handler,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(handler);
        var result = await handler.HandleAsync(new ListMySessionsQuery(CurrentUserId, CurrentSessionId), cancellationToken);
        return FromResult(result, value => Ok(value));
    }

    /// <summary>End one session (any device of this account). Ending the current one also clears the web cookies.</summary>
    [EndpointSummary("End one session of the account.")]
    [EndpointDescription("Who: any signed-in account, for its own sessions only (another account's session answers 404). Ending the current session also clears the web cookies.")]
    [HttpDelete("{sessionId:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> End(
        Guid sessionId,
        [FromServices] ICommandHandler<EndSessionCommand> handler,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(handler);

        var current = sessionId == CurrentSessionId;
        var reason = current ? SessionRevokeReason.Logout : SessionRevokeReason.RevokedByUser;
        var result = await handler.HandleAsync(new EndSessionCommand(CurrentUserId, sessionId, reason), cancellationToken);
        if (result.IsSuccess && current)
        {
            AuthCookies.Clear(Response);
        }

        return FromResult(result);
    }
}
