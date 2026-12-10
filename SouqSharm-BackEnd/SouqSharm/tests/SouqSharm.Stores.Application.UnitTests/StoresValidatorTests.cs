using FluentValidation.Results;
using SouqSharm.SharedKernel.Errors;
using SouqSharm.SharedKernel.Primitives;
using SouqSharm.Stores.Application.Categories;
using SouqSharm.Stores.Application.Stores;
using SouqSharm.Stores.Application.Validation;
using SouqSharm.Stores.Domain.Errors;

namespace SouqSharm.Stores.Application.UnitTests;

public sealed class StoresValidatorTests
{
    private static readonly ISupportedLanguages Languages = SupportedLanguages.Default;

    private static string[] Codes(ValidationResult result) => result.Errors.Select(e => e.ErrorCode).ToArray();

    private static Dictionary<string, string> Names(string text = "Shop") => new() { ["en"] = text };

    [Fact]
    public void Category_ChecksSlugNamesAndCapabilities()
    {
        var validator = new CreateStoreCategoryCommandValidator(Languages);
        var invalid = validator.Validate(new CreateStoreCategoryCommand("Bad Slug!", new Dictionary<string, string> { ["xx"] = "x" }, false, 512));
        Assert.Contains(StoresErrorCodes.Category.SlugInvalid, Codes(invalid));
        Assert.Contains(StoresErrorCodes.Profile.LanguageUnsupported, Codes(invalid));
        Assert.Contains(StoresErrorCodes.Capabilities.Invalid, Codes(invalid));
        Assert.True(validator.Validate(new CreateStoreCategoryCommand("retail", Names(), false, 1)).IsValid);
        Assert.Contains(SharedKernelErrorCodes.LocalizedText.Empty,
            Codes(new UpdateStoreCategoryCommandValidator(Languages).Validate(new UpdateStoreCategoryCommand(Guid.NewGuid(), new Dictionary<string, string>(), false, 0))));
    }

    [Fact]
    public void CreateAndSubmitStore_CheckCurrencyLanguageAndTexts()
    {
        var create = new CreateStoreCommandValidator(Languages);
        var invalid = create.Validate(new CreateStoreCommand(Guid.NewGuid(), "XYZ", "xx", "", new string('x', 2001), Guid.NewGuid()));
        Assert.Contains(SharedKernelErrorCodes.Currency.NotSupported, Codes(invalid));
        Assert.Contains(StoresErrorCodes.Profile.LanguageUnsupported, Codes(invalid));
        Assert.Contains(StoresErrorCodes.Profile.NameInvalid, Codes(invalid));
        Assert.Contains(StoresErrorCodes.Profile.DescriptionTooLong, Codes(invalid));
        Assert.Contains(SharedKernelErrorCodes.Currency.Empty,
            Codes(create.Validate(new CreateStoreCommand(Guid.NewGuid(), "", "en", "Shop", null, Guid.NewGuid()))));
        Assert.True(create.Validate(new CreateStoreCommand(Guid.NewGuid(), "EGP", "en", "Shop", null, Guid.NewGuid())).IsValid);
        Assert.True(new SubmitStoreProfileCommandValidator(Languages)
            .Validate(new SubmitStoreProfileCommand(Guid.NewGuid(), "ar", "محل", null)).IsValid);
    }

    [Fact]
    public void ProfileTranslations_CheckNamesAndDescriptions()
    {
        var set = new SetStoreProfileCommandValidator(Languages);
        var invalid = set.Validate(new SetStoreProfileCommand(Guid.NewGuid(), "en",
            new Dictionary<string, string> { ["en"] = new string('x', 151) },
            new Dictionary<string, string> { ["en"] = new string('x', 2001) }, Guid.NewGuid()));
        Assert.Contains(StoresErrorCodes.Profile.NameInvalid, Codes(invalid));
        Assert.Contains(StoresErrorCodes.Profile.DescriptionTooLong, Codes(invalid));
        Assert.True(new ApproveStoreProfileCommandValidator(Languages)
            .Validate(new ApproveStoreProfileCommand(Guid.NewGuid(), Guid.NewGuid(), Names(), null, Guid.NewGuid())).IsValid);
        Assert.Contains(SharedKernelErrorCodes.Approval.ReasonRequired,
            Codes(new RejectStoreProfileCommandValidator().Validate(new RejectStoreProfileCommand(Guid.NewGuid(), Guid.NewGuid(), "", Guid.NewGuid()))));
    }

    [Fact]
    public void StatusCommands_CheckReasonsNotesAndCapabilities()
    {
        Assert.Contains(StoresErrorCodes.Status.ReasonRequired,
            Codes(new SuspendStoreCommandValidator().Validate(new SuspendStoreCommand(Guid.NewGuid(), "", Guid.NewGuid()))));
        Assert.Contains(StoresErrorCodes.Status.ReasonRequired,
            Codes(new CloseStoreCommandValidator().Validate(new CloseStoreCommand(Guid.NewGuid(), new string('x', 1001), Guid.NewGuid()))));
        Assert.Contains(StoresErrorCodes.Status.ReasonRequired,
            Codes(new SuspendStoreAndOwnerCommandValidator().Validate(new SuspendStoreAndOwnerCommand(Guid.NewGuid(), "", Guid.NewGuid()))));
        Assert.Contains(StoresErrorCodes.Status.ReasonRequired,
            Codes(new RestoreStoreCommandValidator().Validate(new RestoreStoreCommand(Guid.NewGuid(), new string('x', 1001), Guid.NewGuid()))));
        Assert.True(new RestoreStoreAndOwnerCommandValidator().Validate(new RestoreStoreAndOwnerCommand(Guid.NewGuid(), null, Guid.NewGuid())).IsValid);
        Assert.Contains(StoresErrorCodes.Capabilities.Invalid,
            Codes(new ChangeStoreCapabilitiesCommandValidator().Validate(new ChangeStoreCapabilitiesCommand(Guid.NewGuid(), -1, Guid.NewGuid()))));
    }

    [Fact]
    public void MediaAndLists_CheckFileKeySortOrderStatusAndNumber()
    {
        Assert.Contains(SharedKernelErrorCodes.Media.KeyInvalid,
            Codes(new AddStoreMediaCommandValidator().Validate(new AddStoreMediaCommand(Guid.NewGuid(), "", "image", "logo", -1))));
        Assert.True(new UpdateStoreMediaCommandValidator().Validate(new UpdateStoreMediaCommand(Guid.NewGuid(), Guid.NewGuid(), "key-1", null, 0)).IsValid);
        Assert.Contains(SharedKernelErrorCodes.Approval.ReasonRequired,
            Codes(new RejectStoreMediaCommandValidator().Validate(new RejectStoreMediaCommand(Guid.NewGuid(), Guid.NewGuid(), "", Guid.NewGuid()))));
        var list = new ListStoresQueryValidator();
        Assert.Contains(StoresErrorCodes.Status.Unknown, Codes(list.Validate(new ListStoresQuery("gone", null, null))));
        Assert.Contains(StoresErrorCodes.StoreNumber.Invalid, Codes(list.Validate(new ListStoresQuery(null, null, null, Number: "XX-1"))));
        Assert.True(list.Validate(new ListStoresQuery("Active", null, "shop")).IsValid);
    }

    [Fact]
    public void Settings_CheckCurrencyContactAndLocation()
    {
        Assert.Contains(SharedKernelErrorCodes.Currency.NotSupported,
            Codes(new ChangeStoreCurrencyCommandValidator().Validate(new ChangeStoreCurrencyCommand(Guid.NewGuid(), "BTC", Guid.NewGuid()))));
        var contact = new SetStoreDirectContactCommandValidator();
        Assert.Contains(StoresErrorCodes.Contact.Invalid,
            Codes(contact.Validate(new SetStoreDirectContactCommand(Guid.NewGuid(), "call-me", "Naama", Guid.NewGuid()))));
        Assert.True(contact.Validate(new SetStoreDirectContactCommand(Guid.NewGuid(), null, null, Guid.NewGuid())).IsValid);
        Assert.True(contact.Validate(new SetStoreDirectContactCommand(Guid.NewGuid(), "+201001234567", "Naama Bay", Guid.NewGuid())).IsValid);
        var location = new SetStoreLocationCommandValidator();
        Assert.Contains(StoresErrorCodes.Location.Invalid,
            Codes(location.Validate(new SetStoreLocationCommand(Guid.NewGuid(), 91, 34, null, Guid.NewGuid()))));
        Assert.Contains(StoresErrorCodes.Location.Invalid,
            Codes(location.Validate(new SetStoreLocationCommand(Guid.NewGuid(), 27.9, null, null, Guid.NewGuid()))));
        Assert.True(location.Validate(new SetStoreLocationCommand(Guid.NewGuid(), null, null, null, Guid.NewGuid())).IsValid);
        Assert.True(new SetMyStoreLocationCommandValidator().Validate(new SetMyStoreLocationCommand(Guid.NewGuid(), 27.9, 34.3, "Naama")).IsValid);
    }
}
