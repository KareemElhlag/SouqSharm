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
    [EndpointDescription("Who: staff with permission staff.manage. Creates a staff (team) account with a confirmed email, a password and a set of permissions (catalog.manage, stores.manage, stock.manage, orders.manage, moderation, staff.manage, users.manage, settings.manage). Duplicate email answers 409.")]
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
