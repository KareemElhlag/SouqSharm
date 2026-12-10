using FluentValidation.Results;
using SouqSharm.Commerce.Application.Carts;
using SouqSharm.Commerce.Application.Checkout;
using SouqSharm.Commerce.Application.Orders;
using SouqSharm.Commerce.Application.Validation;
using SouqSharm.Commerce.Domain.Errors;

namespace SouqSharm.Commerce.UnitTests;

public sealed class CommerceValidatorTests
{
    private static string[] Codes(ValidationResult result) => result.Errors.Select(e => e.ErrorCode).ToArray();

    [Fact]
    public void CartQuantity_IsOneToNinetyNine()
    {
        Assert.Contains(CommerceErrorCodes.Cart.QuantityInvalid,
            Codes(new AddToCartCommandValidator().Validate(new AddToCartCommand(Guid.NewGuid(), Guid.NewGuid(), null, null, 0))));
        Assert.Contains(CommerceErrorCodes.Cart.QuantityInvalid,
            Codes(new ChangeCartLineCommandValidator().Validate(new ChangeCartLineCommand(Guid.NewGuid(), Guid.NewGuid(), 100))));
        Assert.True(new AddToCartCommandValidator().Validate(new AddToCartCommand(Guid.NewGuid(), Guid.NewGuid(), null, null, 2)).IsValid);
    }

    [Fact]
    public void Checkout_RequiresABoundedIdempotencyKey()
    {
        var validator = new CheckoutCommandValidator();
        Assert.Contains(CommerceErrorCodes.Checkout.KeyRequired, Codes(validator.Validate(new CheckoutCommand(Guid.NewGuid(), "", null))));
        Assert.Contains(CommerceErrorCodes.Checkout.KeyRequired, Codes(validator.Validate(new CheckoutCommand(Guid.NewGuid(), new string('x', 101), null))));
        Assert.True(validator.Validate(new CheckoutCommand(Guid.NewGuid(), "order-1", null)).IsValid);
    }

    [Fact]
    public void OrderStatus_ChecksKnownStatusAndCancellationNote()
    {
        var validator = new ChangeOrderStatusCommandValidator();
        Assert.Contains(CommerceErrorCodes.Order.InvalidTransition,
            Codes(validator.Validate(new ChangeOrderStatusCommand(Guid.NewGuid(), "Requested", null, Guid.NewGuid()))));
        Assert.Contains(CommerceErrorCodes.Order.InvalidTransition,
            Codes(validator.Validate(new ChangeOrderStatusCommand(Guid.NewGuid(), "gone", null, Guid.NewGuid()))));
        Assert.Contains(CommerceErrorCodes.Order.ReasonRequired,
            Codes(validator.Validate(new ChangeOrderStatusCommand(Guid.NewGuid(), "Cancelled", null, Guid.NewGuid()))));
        Assert.Contains(CommerceErrorCodes.Order.ReasonRequired,
            Codes(validator.Validate(new ChangeOrderStatusCommand(Guid.NewGuid(), "Contacted", new string('x', 1001), Guid.NewGuid()))));
        Assert.True(validator.Validate(new ChangeOrderStatusCommand(Guid.NewGuid(), "Contacted", null, Guid.NewGuid())).IsValid);
        Assert.True(validator.Validate(new ChangeOrderStatusCommand(Guid.NewGuid(), "Cancelled", "customer asked", Guid.NewGuid())).IsValid);
    }
}
