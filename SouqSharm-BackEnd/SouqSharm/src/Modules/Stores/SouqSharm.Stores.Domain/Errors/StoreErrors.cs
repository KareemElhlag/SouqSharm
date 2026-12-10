using System.Globalization;
using SouqSharm.SharedKernel.Primitives;
using SouqSharm.SharedKernel.Results;
using SouqSharm.Stores.Domain.Stores;

namespace SouqSharm.Stores.Domain.Errors;

/// <summary>Every Stores domain error, built from <see cref="StoresErrorCodes"/>.</summary>
public static class StoreErrors
{
    public static readonly Error StoreNumberInvalid = new(StoresErrorCodes.StoreNumber.Invalid);
    public static readonly Error CategorySlugInvalid = new(StoresErrorCodes.Category.SlugInvalid);
    public static readonly Error CapabilitiesInvalid = new(StoresErrorCodes.Capabilities.Invalid);
    public static readonly Error StoreClosed = new(StoresErrorCodes.Store.Closed);
    public static readonly Error ProfileNotApproved = new(StoresErrorCodes.Activation.ProfileNotApproved);
    public static readonly Error OwnerMissing = new(StoresErrorCodes.Activation.OwnerMissing);
    public static readonly Error OwnerAlreadyLinked = new(StoresErrorCodes.Owner.AlreadyLinked);
    public static readonly Error OwnerNotLinked = new(StoresErrorCodes.Owner.NotLinked);
    public static readonly Error OwnerRequiredWhileActive = new(StoresErrorCodes.Owner.RequiredWhileActive);
    public static readonly Error StoreNotFound = new(StoresErrorCodes.Store.NotFound);
    public static readonly Error CategoryNotFound = new(StoresErrorCodes.Category.NotFound);
    public static readonly Error CategorySlugTaken = new(StoresErrorCodes.Category.SlugTaken);
    public static readonly Error StatusInvalid = new(StoresErrorCodes.Status.Unknown);
    public static readonly Error AccountNotFound = new(StoresErrorCodes.Owner.AccountNotFound);
    public static readonly Error NotMerchant = new(StoresErrorCodes.Owner.NotMerchant);
    public static readonly Error AccountInactive = new(StoresErrorCodes.Owner.AccountInactive);
    public static readonly Error AccountNotVerified = new(StoresErrorCodes.Owner.AccountNotVerified);
    public static readonly Error MerchantHasStore = new(StoresErrorCodes.Owner.MerchantHasStore);
    public static readonly Error LanguageUnsupported = new(StoresErrorCodes.Profile.LanguageUnsupported);
    public static readonly Error Panorama360NotAllowed = new(StoresErrorCodes.Media.Panorama360NotAllowed);
    public static readonly Error MediaNotFound = new(StoresErrorCodes.Media.NotFound);

    public static Error TooManyMedia(int max) => new(StoresErrorCodes.Media.TooMany, ("max", Text(max)));
    public static readonly Error SourceLanguageMissing = new(StoresErrorCodes.Profile.SourceLanguageMissing);
    public static readonly Error EditPending = new(StoresErrorCodes.Profile.EditPending);
    public static readonly Error NoPendingEdit = new(StoresErrorCodes.Profile.NoPendingEdit);
    public static readonly Error StaleRevision = new(StoresErrorCodes.Profile.StaleRevision);
    public static readonly Error ContactNotAllowed = new(StoresErrorCodes.Contact.NotAllowed);
    public static readonly Error LocationInvalid = new(StoresErrorCodes.Location.Invalid);
    public static readonly Error AddressMissing = new(StoresErrorCodes.Location.AddressMissing);
    public static readonly Error ProfileStoreHasOwner = new(StoresErrorCodes.Profile.StoreHasOwner);
    public static readonly Error CurrencyLockedByListings = new(StoresErrorCodes.Currency.LockedByListings);

    public static Error InvalidTransition(StoreStatus from, StoreStatus to) =>
        new(StoresErrorCodes.Status.InvalidTransition, ("from", from.ToString()), ("to", to.ToString()));

    public static Error ReasonRequired(int max) => new(StoresErrorCodes.Status.ReasonRequired, ("max", Text(max)));

    public static Error NameInvalid(int max) => new(StoresErrorCodes.Profile.NameInvalid, ("max", Text(max)));

    public static Error DescriptionTooLong(int max) => new(StoresErrorCodes.Profile.DescriptionTooLong, ("max", Text(max)));

    public static Error TranslationMissing(LanguageCode language) =>
        new(StoresErrorCodes.Profile.TranslationMissing, ("language", language.ToIsoCode()));

    public static Error ContactInvalid(int max) => new(StoresErrorCodes.Contact.Invalid, ("max", Text(max)));

    private static string Text(int value) => value.ToString(CultureInfo.InvariantCulture);
}
