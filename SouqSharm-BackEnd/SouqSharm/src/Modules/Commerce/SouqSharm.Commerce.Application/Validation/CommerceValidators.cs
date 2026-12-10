using System.Globalization;
using FluentValidation;
using SouqSharm.Commerce.Application.Carts;
using SouqSharm.Commerce.Application.Checkout;
using SouqSharm.Commerce.Application.Orders;
using SouqSharm.Commerce.Domain.Carts;
using SouqSharm.Commerce.Domain.Errors;
using SouqSharm.Commerce.Domain.Orders;

namespace SouqSharm.Commerce.Application.Validation;

// Request shape only, mirroring what the handlers/domain already refuse, with the same catalog codes.
// Availability, prices, stock and status transitions stay in the handlers/domain.

public sealed class AddToCartCommandValidator : AbstractValidator<AddToCartCommand>
{
    public AddToCartCommandValidator() =>
        RuleFor(x => x.Quantity).InclusiveBetween(1, Cart.MaxQuantity).WithErrorCode(CommerceErrorCodes.Cart.QuantityInvalid);
}

public sealed class ChangeCartLineCommandValidator : AbstractValidator<ChangeCartLineCommand>
{
    public ChangeCartLineCommandValidator() =>
        RuleFor(x => x.Quantity).InclusiveBetween(1, Cart.MaxQuantity).WithErrorCode(CommerceErrorCodes.Cart.QuantityInvalid);
}

public sealed class CheckoutCommandValidator : AbstractValidator<CheckoutCommand>
{
    public CheckoutCommandValidator() =>
        RuleFor(x => x.IdempotencyKey).NotNull().WithErrorCode(CommerceErrorCodes.Checkout.KeyRequired).Length(1, CheckoutHandler.MaxKeyLength).WithErrorCode(CommerceErrorCodes.Checkout.KeyRequired);
}

public sealed class ChangeOrderStatusCommandValidator : AbstractValidator<ChangeOrderStatusCommand>
{
    public ChangeOrderStatusCommandValidator()
    {
        RuleFor(x => x.Status)
            .Must(status => Enum.TryParse<OrderStatus>(status, ignoreCase: true, out var parsed)
                && Enum.IsDefined(parsed)
                && parsed != OrderStatus.Requested)
            .WithErrorCode(CommerceErrorCodes.Order.InvalidTransition)
            .WithState((_, status) => new Dictionary<string, string>(StringComparer.Ordinal)
            {
                ["from"] = "?",
                ["to"] = status ?? string.Empty,
            });
        RuleFor(x => x.Note).MaximumLength(OrderRequest.MaxNoteLength).WithErrorCode(CommerceErrorCodes.Order.ReasonRequired);
        RuleFor(x => x.Note)
            .Must((command, note) => !string.Equals(command.Status?.Trim(), nameof(OrderStatus.Cancelled), StringComparison.OrdinalIgnoreCase)
                || !string.IsNullOrWhiteSpace(note))
            .WithErrorCode(CommerceErrorCodes.Order.ReasonRequired)
            .WithState((_, _) => new Dictionary<string, string>(StringComparer.Ordinal)
            {
                ["max"] = OrderRequest.MaxNoteLength.ToString(CultureInfo.InvariantCulture),
            });
    }
}
