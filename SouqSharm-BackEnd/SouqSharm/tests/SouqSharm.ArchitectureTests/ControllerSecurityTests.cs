using System.Reflection;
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
    private static readonly Assembly[] ControllerAssemblies = [typeof(IdentityModule).Assembly, typeof(NotificationCenterModule).Assembly, typeof(Program).Assembly];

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
            .Any(attribute => attribute.GetType().Name is "AuthorizeAttribute" or "AllowAnonymousAttribute");
}
