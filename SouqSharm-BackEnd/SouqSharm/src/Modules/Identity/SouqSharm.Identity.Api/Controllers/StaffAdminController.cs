using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using SouqSharm.Api.Shared.Security;
using SouqSharm.Identity.Application.Staff;
using SouqSharm.SharedKernel.Abstractions;
using SouqSharm.SharedKernel.Messaging;

namespace SouqSharm.Identity.Api.Controllers;

/// <summary>Internal team accounts (team dashboard).</summary>
[Route("api/admin/staff")]
[RequirePermission(StaffPermissions.StaffManage)]
public sealed class StaffAdminController : IdentityControllerBase
{
    [EndpointSummary("List staff accounts.")]
    [EndpointDescription("Who: staff with permission staff.manage. Every staff member with their permissions.")]
    [HttpGet]
    [ProducesResponseType<IReadOnlyList<StaffResponse>>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> List(
        [FromServices] IQueryHandler<ListStaffQuery, IReadOnlyList<StaffResponse>> handler,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(handler);
        var result = await handler.HandleAsync(new ListStaffQuery(), cancellationToken);
        return FromResult(result, value => Ok(value));
    }

    [EndpointSummary("Create a staff account.")]
    [EndpointDescription("Who: staff with permission staff.manage. Creates a staff (team) account with a confirmed email, a password and a set of permissions (catalog.manage, stores.manage, stock.manage, orders.manage, moderation, staff.manage, users.manage, settings.manage, audit.read). Duplicate email answers 409.")]
    [HttpPost]
    [ProducesResponseType<CreateStaffResponse>(StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> Create(
        CreateStaffCommand command,
        [FromServices] ICommandHandler<CreateStaffCommand, CreateStaffResponse> handler,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(handler);
        var result = await handler.HandleAsync(command, cancellationToken);
        return FromResult(result, response => Created($"/api/admin/staff/{response.UserId}", response));
    }

    [EndpointSummary("Replace a staff member's permissions.")]
    [EndpointDescription("Who: staff with permission staff.manage. The new list replaces the old one and applies to the member's next requests (permissions are read live). Unknown permission names answer 400; unknown staff id 404.")]
    [HttpPut("{id:guid}/permissions")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> SetPermissions(
        Guid id,
        SetStaffPermissionsBody body,
        [FromServices] ICommandHandler<SetStaffPermissionsCommand> handler,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(body);
        ArgumentNullException.ThrowIfNull(handler);
        return FromResult(await handler.HandleAsync(new SetStaffPermissionsCommand(id, body.Permissions), cancellationToken));
    }

    [EndpointSummary("Terminate a staff member.")]
    [EndpointDescription("Who: staff with permission staff.manage. Stops the member at once without deleting anything: the account becomes Suspended with the reason, every session ends (refresh refused, access tokens refused on this server at once and on others within 30 seconds), admin requests answer 403 and sign-in is refused. Recorded in the audit trail (identity.staff.terminated). Refused with 409 for your own account (ID.Staff.CannotTerminateSelf) and for the last active member holding staff.manage (ID.Staff.LastAdmin). Body example: {\"reason\":\"Left the team\"}.")]
    [HttpPost("{id:guid}/terminate")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Terminate(
        Guid id,
        TerminateStaffBody body,
        [FromServices] ICommandHandler<TerminateStaffCommand> handler,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(body);
        ArgumentNullException.ThrowIfNull(handler);
        return FromResult(await handler.HandleAsync(new TerminateStaffCommand(id, body.Reason, User.UserId()), cancellationToken));
    }

    [EndpointSummary("Reactivate a terminated staff member.")]
    [EndpointDescription("Who: staff with permission staff.manage. Suspended to Active; the member must sign in again (no old session comes back) and keeps the permissions they had. Recorded in the audit trail (identity.staff.reactivated). Not Suspended answers 409.")]
    [HttpPost("{id:guid}/reactivate")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Reactivate(Guid id, [FromServices] ICommandHandler<ReactivateStaffCommand> handler, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(handler);
        return FromResult(await handler.HandleAsync(new ReactivateStaffCommand(id, User.UserId()), cancellationToken));
    }
}

/// <summary>The signed-in staff member (team dashboard header and menu).</summary>
[Route("api/admin/me")]
[Authorize(Policy = AuthPolicies.Staff)]
public sealed class StaffMeController : IdentityControllerBase
{
    [EndpointSummary("Get the signed-in staff member.")]
    [EndpointDescription("Who: staff accounts only (403 for customers and merchants). Returns the member and the permissions the admin UI uses to show or hide sections.")]
    [HttpGet]
    [ProducesResponseType<StaffResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> Get(
        [FromServices] IQueryHandler<GetStaffMeQuery, StaffResponse> handler,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(handler);
        var result = await handler.HandleAsync(new GetStaffMeQuery(CurrentUserId), cancellationToken);
        return FromResult(result, value => Ok(value));
    }
}

public sealed record SetStaffPermissionsBody(IReadOnlyList<string> Permissions);

public sealed record TerminateStaffBody(string? Reason);
