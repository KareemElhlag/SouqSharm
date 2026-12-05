using System.Reflection;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SouqSharm.Api.Shared.Security;
using SouqSharm.Commerce.Api.Controllers;

namespace SouqSharm.ArchitectureTests;

/// <summary>The checkout contract: the idempotency key comes from the header, and only verified customers can buy.</summary>
public sealed class CommerceEndpointTests
{
    [Fact]
    public void Checkout_TakesTheIdempotencyKey_FromTheHeader()
    {
        var parameter = typeof(CheckoutController).GetMethod(nameof(CheckoutController.Checkout))!
            .GetParameters()
            .Single(p => p.Name == "idempotencyKey");

        Assert.Equal("Idempotency-Key", parameter.GetCustomAttribute<FromHeaderAttribute>()?.Name);
    }

    [Fact]
    public void Checkout_NeedsAVerifiedCustomer()
    {
        var policies = typeof(CheckoutController).GetCustomAttributes<AuthorizeAttribute>().Select(a => a.Policy).ToList();

        Assert.Contains(AuthPolicies.Individual, policies);
        Assert.Contains(AuthPolicies.Verified, policies);
    }

    [Fact]
    public void MerchantOrders_AreReadOnly()
    {
        var verbs = typeof(MerchantOrdersController).GetMethods(BindingFlags.Instance | BindingFlags.Public | BindingFlags.DeclaredOnly)
            .SelectMany(m => m.GetCustomAttributes<Microsoft.AspNetCore.Mvc.Routing.HttpMethodAttribute>())
            .SelectMany(a => a.HttpMethods)
            .Distinct()
            .ToList();

        Assert.Equal(["GET"], verbs);
    }
}
