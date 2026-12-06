using System.Reflection;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Routing;
using SouqSharm.Identity.Api;
using SouqSharm.SharedServices.NotificationCenter.Api;

namespace SouqSharm.ArchitectureTests;

/// <summary>
/// Every controller action is documented for Swagger: [EndpointSummary] (one line) and [EndpointDescription] (who calls
/// it, rules, side effects). A new endpoint without them fails here.
/// </summary>
public sealed class EndpointDocumentationTests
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
    public void EveryEndpoint_HasASummaryAndADescription()
    {
        var missing = Actions()
            .Where(action =>
                string.IsNullOrWhiteSpace(action.Method.GetCustomAttribute<EndpointSummaryAttribute>()?.Summary)
                || string.IsNullOrWhiteSpace(action.Method.GetCustomAttribute<EndpointDescriptionAttribute>()?.Description))
            .Select(action => action.Name)
            .ToList();

        Assert.True(missing.Count == 0, "Endpoints without [EndpointSummary] and [EndpointDescription]: " + string.Join(", ", missing));
    }

    [Fact]
    public void Summaries_AreOneShortLine()
    {
        var tooLong = Actions()
            .Select(action => (action.Name, Summary: action.Method.GetCustomAttribute<EndpointSummaryAttribute>()?.Summary ?? string.Empty))
            .Where(item => item.Summary.Length > 120 || item.Summary.Contains('\n', StringComparison.Ordinal))
            .Select(item => item.Name)
            .ToList();

        Assert.True(tooLong.Count == 0, "Summaries must be one line of at most 120 characters: " + string.Join(", ", tooLong));
    }

    [Fact]
    public void Endpoints_AreFound()
    {
        Assert.True(Actions().Count() >= 149, "Expected at least the 149 documented controller actions.");
    }

    private static IEnumerable<(string Name, MethodInfo Method)> Actions() =>
        ControllerAssemblies
            .SelectMany(assembly => assembly.GetTypes())
            .Where(type => type.IsClass && !type.IsAbstract && typeof(ControllerBase).IsAssignableFrom(type))
            .SelectMany(controller => controller
                .GetMethods(BindingFlags.Instance | BindingFlags.Public | BindingFlags.DeclaredOnly)
                .Where(method => !method.IsSpecialName && method.GetCustomAttributes<HttpMethodAttribute>().Any())
                .Select(method => ($"{controller.Name}.{method.Name}", method)));
}
