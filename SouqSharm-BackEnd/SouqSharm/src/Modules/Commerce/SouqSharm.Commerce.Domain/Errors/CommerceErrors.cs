using System.Globalization;
using SouqSharm.SharedKernel.Results;

namespace SouqSharm.Commerce.Domain.Errors;

public static class CommerceErrors
{
    public static readonly Error NotPhysical = new(CommerceErrorCodes.Cart.NotPhysical);
    public static readonly Error LineNotFound = new(CommerceErrorCodes.Cart.LineNotFound);
    public static readonly Error EmptyCart = new(CommerceErrorCodes.Checkout.EmptyCart);
    public static readonly Error CurrencyUnsupported = new(CommerceErrorCodes.Checkout.CurrencyUnsupported);
    public static readonly Error NotCustomer = new(CommerceErrorCodes.Customer.NotCustomer);
    public static readonly Error CustomerInactive = new(CommerceErrorCodes.Customer.Inactive);
    public static readonly Error OrderNotFound = new(CommerceErrorCodes.Order.NotFound);

    public static Error NotAvailable(string reason) => new(CommerceErrorCodes.Cart.NotAvailable, ("reason", reason));

    public static Error QuantityInvalid(int max) => new(CommerceErrorCodes.Cart.QuantityInvalid, ("max", Text(max)));

    public static Error TooManyLines(int max) => new(CommerceErrorCodes.Cart.TooManyLines, ("max", Text(max)));

    public static Error CartChanged(int count) => new(CommerceErrorCodes.Checkout.CartChanged, ("count", Text(count)));

    public static Error KeyRequired(int max) => new(CommerceErrorCodes.Checkout.KeyRequired, ("max", Text(max)));

    public static Error InvalidTransition(string from, string to) => new(CommerceErrorCodes.Order.InvalidTransition, ("from", from), ("to", to));

    public static Error ReasonRequired(int max) => new(CommerceErrorCodes.Order.ReasonRequired, ("max", Text(max)));

    private static string Text(int value) => value.ToString(CultureInfo.InvariantCulture);
}
