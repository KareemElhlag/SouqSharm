namespace SouqSharm.Stores.Domain.Errors;

/// <summary>The only place in code where Stores error keys are written (catalog: Stores.errors.json).</summary>
public static class StoresErrorCodes
{
    public static class StoreNumber
    {
        public const string Invalid = "STR.StoreNumber.Invalid";
    }

    public static class Category
    {
        public const string SlugInvalid = "STR.Category.SlugInvalid";
        public const string NotFound = "STR.Category.NotFound";
        public const string SlugTaken = "STR.Category.SlugTaken";
    }

    public static class Capabilities
    {
        public const string Invalid = "STR.Capabilities.Invalid";
    }

    public static class Status
    {
        public const string InvalidTransition = "STR.Status.InvalidTransition";
        public const string ReasonRequired = "STR.Status.ReasonRequired";
        public const string Unknown = "STR.Status.Unknown";
    }

    public static class Store
    {
        public const string Closed = "STR.Store.Closed";
        public const string NotFound = "STR.Store.NotFound";
    }

    public static class Activation
    {
        public const string ProfileNotApproved = "STR.Activation.ProfileNotApproved";
        public const string OwnerMissing = "STR.Activation.OwnerMissing";
    }

    public static class Owner
    {
        public const string AlreadyLinked = "STR.Owner.AlreadyLinked";
        public const string NotLinked = "STR.Owner.NotLinked";
        public const string RequiredWhileActive = "STR.Owner.RequiredWhileActive";
        public const string AccountNotFound = "STR.Owner.AccountNotFound";
        public const string NotMerchant = "STR.Owner.NotMerchant";
        public const string AccountInactive = "STR.Owner.AccountInactive";
        public const string AccountNotVerified = "STR.Owner.AccountNotVerified";
        public const string MerchantHasStore = "STR.Owner.MerchantHasStore";
    }

    public static class Profile
    {
        public const string NameInvalid = "STR.Profile.NameInvalid";
        public const string DescriptionTooLong = "STR.Profile.DescriptionTooLong";
        public const string SourceLanguageMissing = "STR.Profile.SourceLanguageMissing";
        public const string TranslationMissing = "STR.Profile.TranslationMissing";
        public const string EditPending = "STR.Profile.EditPending";
        public const string NoPendingEdit = "STR.Profile.NoPendingEdit";
        public const string StaleRevision = "STR.Profile.StaleRevision";
        public const string LanguageUnsupported = "STR.Profile.LanguageUnsupported";
        public const string StoreHasOwner = "STR.Profile.StoreHasOwner";
    }

    public static class Contact
    {
        public const string NotAllowed = "STR.Contact.NotAllowed";
        public const string Invalid = "STR.Contact.Invalid";
    }

    public static class Location
    {
        public const string Invalid = "STR.Location.Invalid";
        public const string AddressMissing = "STR.Location.AddressMissing";
    }

    public static class Currency
    {
        public const string LockedByListings = "STR.Currency.LockedByListings";
    }

    public static class Media
    {
        public const string Panorama360NotAllowed = "STR.Media.Panorama360NotAllowed";
        public const string TooMany = "STR.Media.TooMany";
        public const string NotFound = "STR.Media.NotFound";
    }
}
