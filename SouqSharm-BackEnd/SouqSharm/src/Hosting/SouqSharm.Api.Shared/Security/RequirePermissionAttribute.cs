using Microsoft.AspNetCore.Authorization;
using SouqSharm.SharedKernel.Abstractions;

namespace SouqSharm.Api.Shared.Security;

/// <summary>
/// Staff only, with this permission (<see cref="StaffPermissions"/>). The permission is read live from Identity on
/// every request (briefly cached), so taking it away works without signing the person out.
/// </summary>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method, AllowMultiple = true, Inherited = true)]
public sealed class RequirePermissionAttribute(string permission) : AuthorizeAttribute(PolicyFor(permission))
{
    public const string PolicyPrefix = "perm:";

    public string Permission { get; } = permission;

    public static string PolicyFor(string permission) => PolicyPrefix + permission;
}
