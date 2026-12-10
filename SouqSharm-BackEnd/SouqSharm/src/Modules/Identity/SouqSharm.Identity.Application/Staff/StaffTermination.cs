using SouqSharm.Identity.Application.Abstractions;
using SouqSharm.Identity.Application.Accounts;
using SouqSharm.Identity.Application.Auth.Common;
using SouqSharm.Identity.Contracts;
using SouqSharm.Identity.Domain.Staff;
using SouqSharm.Identity.Domain.Users;
using SouqSharm.SharedKernel.Abstractions;
using SouqSharm.SharedKernel.Messaging;
using SouqSharm.SharedKernel.Results;

namespace SouqSharm.Identity.Application.Staff;

/// <summary>POST /api/admin/staff/{id}/terminate: the member stops working for the team; history and audit stay.</summary>
public sealed record TerminateStaffCommand(Guid StaffId, string? Reason, Guid ActorId) : ICommand;

/// <summary>POST /api/admin/staff/{id}/reactivate: the member may sign in again (old sessions stay revoked).</summary>
public sealed record ReactivateStaffCommand(Guid StaffId, Guid ActorId) : ICommand;

/// <summary>
/// Terminates a staff member with the account suspension every account uses: status Suspended with reason, actor and
/// time; every session revoked, so refresh fails and access tokens are refused (this server at once, others within the
/// validator cache time); sign-in refused while suspended. The permission cache is cleared so the next admin request is
/// refused. Nothing is deleted. Refused for oneself and for the last active member who can manage staff.
/// </summary>
internal sealed class TerminateStaffHandler(
    IStaffRepository staff,
    IAccountSuspension suspension,
    IStaffPermissionReader permissions,
    IAuditLog audit) : ICommandHandler<TerminateStaffCommand>
{
    public async Task<Result> HandleAsync(TerminateStaffCommand command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);

        var member = await staff.GetByIdAsync(new UserId(command.StaffId), cancellationToken).ConfigureAwait(false);
        if (member is null)
        {
            return StaffErrors.NotFound;
        }

        if (command.StaffId == command.ActorId)
        {
            return StaffErrors.CannotTerminateSelf;
        }

        var reason = UserAdmin.Reason(command.Reason);
        if (reason.IsFailure)
        {
            return reason.Error;
        }

        if (member.Status == UserStatus.Active && member.Has(StaffPermissions.StaffManage))
        {
            var others = (await staff.ListAsync(cancellationToken).ConfigureAwait(false))
                .Count(s => s.Id != member.Id && s.Status == UserStatus.Active && s.Has(StaffPermissions.StaffManage));
            if (others == 0)
            {
                return StaffErrors.LastAdmin;
            }
        }

        var suspended = await suspension.SuspendAsync(command.StaffId, reason.Value, command.ActorId, cancellationToken).ConfigureAwait(false);
        if (suspended.IsFailure)
        {
            return suspended;
        }

        permissions.Forget(command.StaffId);
        await audit.RecordAsync(
            AuditActions.StaffTerminated, nameof(StaffMember), command.StaffId.ToString(),
            new Dictionary<string, string?>(StringComparer.Ordinal) { ["reason"] = reason.Value },
            cancellationToken: cancellationToken).ConfigureAwait(false);
        return Result.Success();
    }
}

internal sealed class ReactivateStaffHandler(
    IStaffRepository staff,
    IAccountSuspension suspension,
    IStaffPermissionReader permissions,
    IAuditLog audit) : ICommandHandler<ReactivateStaffCommand>
{
    public async Task<Result> HandleAsync(ReactivateStaffCommand command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);

        var member = await staff.GetByIdAsync(new UserId(command.StaffId), cancellationToken).ConfigureAwait(false);
        if (member is null)
        {
            return StaffErrors.NotFound;
        }

        var reactivated = await suspension.ReactivateAsync(command.StaffId, command.ActorId, cancellationToken).ConfigureAwait(false);
        if (reactivated.IsFailure)
        {
            return reactivated;
        }

        permissions.Forget(command.StaffId);
        await audit.RecordAsync(
            AuditActions.StaffReactivated, nameof(StaffMember), command.StaffId.ToString(),
            cancellationToken: cancellationToken).ConfigureAwait(false);
        return Result.Success();
    }
}
