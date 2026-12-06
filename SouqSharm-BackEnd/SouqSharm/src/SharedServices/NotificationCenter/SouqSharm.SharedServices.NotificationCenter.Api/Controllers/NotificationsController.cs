using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using SouqSharm.Api.Shared.Controllers;
using SouqSharm.SharedKernel.Abstractions;
using SouqSharm.SharedKernel.Messaging;
using SouqSharm.SharedKernel.Paging;
using SouqSharm.SharedServices.NotificationCenter.Application.Inbox;

namespace SouqSharm.SharedServices.NotificationCenter.Api.Controllers;

/// <summary>The signed-in user's in-app notification center. The user always comes from the token, never the request.</summary>
[Route("api/notifications")]
[Authorize]
public sealed class NotificationsController(ICurrentUser currentUser) : ApiControllerBase
{
    private Guid UserId => currentUser.UserId ?? throw new InvalidOperationException("Authorized request without a user id.");

    /// <summary>Newest first. pageSize at most 50.</summary>
    [EndpointSummary("List my in-app notifications.")]
    [EndpointDescription("Who: any signed-in account. Newest first, optionally only unread ones; pageSize at most 50. Notifications are created by the modules (for example booking requests and status changes) through the notification center.")]
    [HttpGet]
    [ProducesResponseType<PagedList<NotificationView>>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> List(
        [FromQuery] bool unreadOnly,
        [FromQuery] int page,
        [FromQuery] int pageSize,
        [FromServices] IQueryHandler<ListMyNotificationsQuery, PagedList<NotificationView>> handler,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(handler);
        var query = new ListMyNotificationsQuery(UserId, unreadOnly, page <= 0 ? 1 : page, pageSize <= 0 ? PageRequest.DefaultPageSize : pageSize);
        return FromResult(await handler.HandleAsync(query, cancellationToken), value => Ok(value));
    }

    [EndpointSummary("Count my unread notifications.")]
    [EndpointDescription("Who: any signed-in account. The number for the bell badge.")]
    [HttpGet("unread-count")]
    [ProducesResponseType<UnreadCountResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> UnreadCount(
        [FromServices] IQueryHandler<CountMyUnreadNotificationsQuery, int> handler,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(handler);
        return FromResult(await handler.HandleAsync(new CountMyUnreadNotificationsQuery(UserId), cancellationToken), count => Ok(new UnreadCountResponse(count)));
    }

    [EndpointSummary("Mark one notification as read.")]
    [EndpointDescription("Who: any signed-in account, for its own notifications (another account's id answers 404).")]
    [HttpPost("{id:guid}/read")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> MarkRead(
        Guid id,
        [FromServices] ICommandHandler<MarkNotificationReadCommand> handler,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(handler);
        return FromResult(await handler.HandleAsync(new MarkNotificationReadCommand(UserId, id), cancellationToken));
    }

    [EndpointSummary("Mark all my notifications as read.")]
    [EndpointDescription("Who: any signed-in account. Marks every unread notification of the account as read.")]
    [HttpPost("read-all")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> MarkAllRead(
        [FromServices] ICommandHandler<MarkAllNotificationsReadCommand> handler,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(handler);
        return FromResult(await handler.HandleAsync(new MarkAllNotificationsReadCommand(UserId), cancellationToken));
    }
}

public sealed record UnreadCountResponse(int Count);
