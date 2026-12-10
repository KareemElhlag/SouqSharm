using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using SouqSharm.Api.Shared.Security;
using SouqSharm.Identity.Application.Accounts;
using SouqSharm.SharedKernel.Abstractions;
using SouqSharm.SharedKernel.Messaging;
using SouqSharm.SharedKernel.Paging;

namespace SouqSharm.Identity.Api.Controllers;

/// <summary>User management for the team dashboard: individuals and merchants (staff stay in /api/admin/staff).</summary>
[Route("api/admin/users")]
[RequirePermission(StaffPermissions.UsersManage)]
public sealed class AdminUsersController : IdentityControllerBase
{
    [EndpointSummary("List customer and merchant accounts.")]
    [EndpointDescription("Who: staff with users.manage. Individual and merchant accounts (staff accounts are not listed), newest first, paged (pageSize up to 100). Filters: type (individual or merchant), status (Active, Suspended or Closed) and search over the email, the phone and the name. An unknown type or status answers 400. Example: GET /api/admin/users?type=merchant&status=Active&search=ahmed&page=1&pageSize=20.")]
    [HttpGet]
    [ProducesResponseType<PagedList<UserListItem>>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> List(
        [FromQuery] string? type,
        [FromQuery] string? status,
        [FromQuery] string? search,
        [FromQuery] int page,
        [FromQuery] int pageSize,
        [FromServices] IQueryHandler<ListUsersQuery, PagedList<UserListItem>> handler,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(handler);
        var query = new ListUsersQuery(type, status, search, Math.Max(page, 1), pageSize <= 0 ? PageRequest.DefaultPageSize : pageSize);
        return FromResult(await handler.HandleAsync(query, cancellationToken), list => Ok(list));
    }

    [EndpointSummary("Get one customer or merchant account.")]
    [EndpointDescription("Who: staff with users.manage. Account type and status, email and phone with their confirmation flags, preferred language, creation and last sign-in times, and when suspended the reason, who did it and when. For a merchant, the linked store (id, number, status) when there is one. Staff accounts and unknown ids answer 404. For a customer, the saved addresses (staff only: they never appear in merchant, order, booking or WhatsApp output and are never required).")]
    [HttpGet("{id:guid}")]
    [ProducesResponseType<UserAccountResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Get(
        Guid id,
        [FromServices] IQueryHandler<GetUserAccountQuery, UserAccountResponse> handler,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(handler);
        return FromResult(await handler.HandleAsync(new GetUserAccountQuery(id), cancellationToken), user => Ok(user));
    }

    [EndpointSummary("Suspend an account with a reason.")]
    [EndpointDescription("Who: staff with users.manage. Active to Suspended with a reason (up to 1000 characters) kept on the account. Sign-in and refresh are refused and every session ends at once. A merchant whose store is Active is suspended together with the store through the same rule as POST /api/admin/stores/{id}/suspend-with-owner (both or neither); any other account is suspended alone. Recorded in the audit trail (identity.user.suspended). Not Active answers 409. Body example: {\"reason\":\"Fraud reports\"}. In the same transaction the customer's open purchase requests (Requested, Contacted, Paid) and booking requests (Requested, Contacted, Confirmed) go On Hold with the same reason (Shipped, Delivered, Completed and Cancelled are left alone); the stock stays reserved, the 48-hour expiry skips them and the customer gets an in-app notice. For a merchant with a live store the store's requests are held by the store-and-owner suspension.")]
    [HttpPost("{id:guid}/suspend")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Suspend(
        Guid id,
        UserReasonBody body,
        [FromServices] ICommandHandler<SuspendUserCommand> handler,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(body);
        ArgumentNullException.ThrowIfNull(handler);
        return FromResult(await handler.HandleAsync(new SuspendUserCommand(id, body.Reason, CurrentUserId), cancellationToken));
    }

    [EndpointSummary("Restore a suspended account.")]
    [EndpointDescription("Who: staff with users.manage. Suspended to Active; the suspension reason is cleared and the person can sign in again. Only the account is restored: a store suspended with its owner stays suspended until the team restores it from the store screen (restore or restore-with-owner). Recorded in the audit trail (identity.user.restored). Not Suspended answers 409. In the same transaction every request the customer had On Hold goes back to the status it had (from its status log), with a notice to the customer, except a request to a store that is still suspended (it stays On Hold until the store is restored); a request back in Requested gets a new 48 hours from now. The audit event lists how many were released.")]
    [HttpPost("{id:guid}/restore")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Restore(
        Guid id,
        [FromServices] ICommandHandler<ReactivateUserCommand> handler,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(handler);
        return FromResult(await handler.HandleAsync(new ReactivateUserCommand(id, CurrentUserId), cancellationToken));
    }

    [EndpointSummary("Close an account for good.")]
    [EndpointDescription("Who: staff with users.manage. Active or Suspended to Closed with a reason (kept in the audit trail, identity.user.closed). Final: a closed account cannot be restored. Every session ends at once. A merchant who still owns a store that is not Closed answers 409 (close the store or unlink the owner first). Already Closed answers 409. Body example: {\"reason\":\"Requested by the customer\"}. A customer with open purchase or booking requests (anything not delivered/completed or cancelled, On Hold included) answers 409 ID.User.HasOpenRequests with both counts: the team cancels them first.")]
    [HttpPost("{id:guid}/close")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Close(
        Guid id,
        UserReasonBody body,
        [FromServices] ICommandHandler<CloseUserCommand> handler,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(body);
        ArgumentNullException.ThrowIfNull(handler);
        return FromResult(await handler.HandleAsync(new CloseUserCommand(id, body.Reason, CurrentUserId), cancellationToken));
    }
}

public sealed record UserReasonBody(string Reason);
