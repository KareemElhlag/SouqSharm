using System.Reflection;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SouqSharm.Api.Shared.Security;
using SouqSharm.Identity.Api;
using SouqSharm.SharedServices.NotificationCenter.Api;

namespace SouqSharm.ArchitectureTests;

/// <summary>
/// Every controller action says who may call it: [Authorize] (or a policy) or [AllowAnonymous], on the action or its
/// controller. The platform's fallback policy already requires a signed-in user, so a forgotten attribute fails closed;
/// this test makes the intent explicit in code review (review finding H1).
/// </summary>
public sealed class ControllerSecurityTests
{
    private static readonly Assembly[] ControllerAssemblies =
    [
        typeof(IdentityModule).Assembly,
        typeof(NotificationCenterModule).Assembly,
        typeof(SouqSharm.SharedServices.Storage.Api.StorageModule).Assembly,
        typeof(SouqSharm.Stores.Api.StoresModule).Assembly,
        typeof(SouqSharm.Listings.Api.ListingsModule).Assembly,
        typeof(SouqSharm.Reviews.Api.ReviewsModule).Assembly,
        typeof(SouqSharm.Commerce.Api.CommerceModule).Assembly,
        typeof(SouqSharm.Bookables.Api.BookablesModule).Assembly,
        typeof(Program).Assembly,
    ];

    [Fact]
    public void EveryControllerAction_DeclaresAuthorizeOrAllowAnonymous()
    {
        var missing = ControllerAssemblies
            .SelectMany(assembly => assembly.GetTypes())
            .Where(IsController)
            .SelectMany(controller => controller
                .GetMethods(BindingFlags.Instance | BindingFlags.Public | BindingFlags.DeclaredOnly)
                .Where(method => !method.IsSpecialName)
                .Where(method => !Declares(method) && !Declares(controller))
                .Select(method => $"{controller.Name}.{method.Name}"))
            .ToList();

        Assert.True(missing.Count == 0, "Actions without [Authorize]/[AllowAnonymous]: " + string.Join(", ", missing));
    }

    /// <summary>
    /// S1: everything under api/admin is for the internal team: a staff permission ([RequirePermission]) or, for the few
    /// "who am I" endpoints, the staff policy. A plain [Authorize] would let any signed-in customer in.
    /// </summary>
    [Fact]
    public void EveryAdminAction_RequiresStaff()
    {
        var missing = ControllerAssemblies
            .SelectMany(assembly => assembly.GetTypes())
            .Where(IsController)
            .Where(controller => controller.GetCustomAttribute<RouteAttribute>()?.Template?.StartsWith("api/admin", StringComparison.Ordinal) == true)
            .SelectMany(controller => controller
                .GetMethods(BindingFlags.Instance | BindingFlags.Public | BindingFlags.DeclaredOnly)
                .Where(method => !method.IsSpecialName)
                .Where(method => !RequiresStaff(method) && !RequiresStaff(controller))
                .Select(method => $"{controller.Name}.{method.Name}"))
            .ToList();

        Assert.True(missing.Count == 0, "Admin actions without [RequirePermission] or the staff policy: " + string.Join(", ", missing));
    }

    private static bool RequiresStaff(MemberInfo member) =>
        member.GetCustomAttributes(inherit: true).Any(attribute =>
            attribute is RequirePermissionAttribute || (attribute is AuthorizeAttribute authorize && authorize.Policy == AuthPolicies.Staff))
        && !member.GetCustomAttributes(inherit: true).Any(attribute => attribute is IAllowAnonymous);

    private static bool IsController(Type type)
    {
        if (!type.IsClass || type.IsAbstract)
        {
            return false;
        }

        for (var current = type.BaseType; current is not null; current = current.BaseType)
        {
            if (current.FullName == "Microsoft.AspNetCore.Mvc.ControllerBase")
            {
                return true;
            }
        }

        return false;
    }

    private static bool Declares(MemberInfo member) =>
        member.GetCustomAttributes(inherit: true)
            .Any(attribute => attribute is IAuthorizeData or IAllowAnonymous);
}
