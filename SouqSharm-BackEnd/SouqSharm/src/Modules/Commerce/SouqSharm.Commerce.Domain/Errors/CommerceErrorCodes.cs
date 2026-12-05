namespace SouqSharm.Commerce.Domain.Errors;

/// <summary>The only place in code where these error keys are written (catalog: Commerce.errors.json).</summary>
public static class CommerceErrorCodes
{
    public static class Cart
    {
        public const string NotAvailable = "COM.Cart.NotAvailable";
        public const string NotPhysical = "COM.Cart.NotPhysical";
        public const string QuantityInvalid = "COM.Cart.QuantityInvalid";
        public const string LineNotFound = "COM.Cart.LineNotFound";
        public const string TooManyLines = "COM.Cart.TooManyLines";
    }

    public static class Checkout
    {
        public const string EmptyCart = "COM.Checkout.EmptyCart";
        public const string CartChanged = "COM.Checkout.CartChanged";
        public const string KeyRequired = "COM.Checkout.KeyRequired";
        public const string CurrencyUnsupported = "COM.Checkout.CurrencyUnsupported";
    }

    public static class Customer
    {
        public const string NotCustomer = "COM.Customer.NotCustomer";
        public const string Inactive = "COM.Customer.Inactive";
    }

    public static class Order
    {
        public const string NotFound = "COM.Order.NotFound";
        public const string InvalidTransition = "COM.Order.InvalidTransition";
        public const string ReasonRequired = "COM.Order.ReasonRequired";
    }
}
