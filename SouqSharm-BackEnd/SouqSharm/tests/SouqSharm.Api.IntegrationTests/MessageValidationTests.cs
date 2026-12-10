using SouqSharm.Api.Shared.Validation;
using SouqSharm.Commerce.Application.Carts;
using SouqSharm.Commerce.Application.Validation;
using SouqSharm.Identity.Application.Staff;
using SouqSharm.Identity.Application.Validation;
using SouqSharm.SharedKernel.Errors;
using SouqSharm.SharedKernel.Primitives;
using SouqSharm.SharedKernel.Results;
using SouqSharm.Stores.Application.Stores;
using SouqSharm.Stores.Application.Validation;

namespace SouqSharm.Api.IntegrationTests;

/// <summary>
/// The pipeline adapter over real module validators: catalog codes, fields and message parameters
/// survive the FluentValidation mapping, so a rejected message reads exactly like a handler refusal.
/// </summary>
public sealed class MessageValidationTests
{
    [Fact]
    public async Task UnknownCurrency_KeepsCatalogCodeFieldAndCodeParameter()
    {
        var validator = new FluentMessageValidator<CreateStoreCommand>(
            new CreateStoreCommandValidator(SupportedLanguages.Default));
        var result = await validator.ValidateAsync(
            new CreateStoreCommand(Guid.NewGuid(), "XYZ", "en", "Shop", null, Guid.NewGuid()), CancellationToken.None);
        var error = Assert.IsType<ValidationError>(result.Error).Errors
            .Single(e => e.Code == SharedKernelErrorCodes.Currency.NotSupported);
        Assert.Equal("currency", error.Field);
        Assert.Equal("XYZ", error.Parameters["code"]);
    }

    [Fact]
    public async Task QuantityRange_SuppliesTheMaxParameter()
    {
        var validator = new FluentMessageValidator<AddToCartCommand>(new AddToCartCommandValidator());
        var result = await validator.ValidateAsync(
            new AddToCartCommand(Guid.NewGuid(), Guid.NewGuid(), null, null, 100), CancellationToken.None);
        var error = Assert.IsType<ValidationError>(result.Error).Errors.Single();
        Assert.Equal("COM.Cart.QuantityInvalid", error.Code);
        Assert.Equal("quantity", error.Field);
        Assert.Equal("99", error.Parameters["max"]);
    }

    [Fact]
    public async Task UnknownPermission_SuppliesThePermissionParameter()
    {
        var validator = new FluentMessageValidator<SetStaffPermissionsCommand>(new SetStaffPermissionsCommandValidator());
        var result = await validator.ValidateAsync(
            new SetStaffPermissionsCommand(Guid.NewGuid(), ["root"]), CancellationToken.None);
        var error = Assert.IsType<ValidationError>(result.Error).Errors.Single();
        Assert.Equal("ID.Staff.UnknownPermission", error.Code);
        Assert.Equal("root", error.Parameters["permission"]);
    }

    [Fact]
    public async Task ValidMessage_Passes()
    {
        var validator = new FluentMessageValidator<AddToCartCommand>(new AddToCartCommandValidator());
        var result = await validator.ValidateAsync(
            new AddToCartCommand(Guid.NewGuid(), Guid.NewGuid(), null, null, 1), CancellationToken.None);
        Assert.True(result.IsSuccess);
    }
}
