using System.Linq.Expressions;
using FluentValidation;
using SouqSharm.SharedKernel.Domain;
using SouqSharm.SharedKernel.Errors;
using SouqSharm.SharedKernel.Primitives;
using SouqSharm.Stores.Application.Categories;
using SouqSharm.Stores.Application.Stores;
using SouqSharm.Stores.Domain.Categories;
using SouqSharm.Stores.Domain.Errors;
using SouqSharm.Stores.Domain.Stores;

namespace SouqSharm.Stores.Application.Validation;

// Request shape only, mirroring what the handlers/domain already refuse, with the same catalog codes.
// Existence, ownership, approval state and category rules that need the database stay in the handlers.

public sealed class CreateStoreCategoryCommandValidator : AbstractValidator<CreateStoreCategoryCommand>
{
    public CreateStoreCategoryCommandValidator(ISupportedLanguages languages)
    {
        ArgumentNullException.ThrowIfNull(languages);
        RuleFor(x => x.Slug).Must(StoreInputRules.IsValidSlug).WithErrorCode(StoresErrorCodes.Category.SlugInvalid);
        StoreInputRules.Names(this, x => x.Names, languages, maxValueLength: null, tooLongCode: null);
        RuleFor(x => x.DefaultCapabilities)
            .Must(capabilities => ((StoreCapabilities)capabilities).IsValid())
            .WithErrorCode(StoresErrorCodes.Capabilities.Invalid);
    }
}

public sealed class UpdateStoreCategoryCommandValidator : AbstractValidator<UpdateStoreCategoryCommand>
{
    public UpdateStoreCategoryCommandValidator(ISupportedLanguages languages)
    {
        ArgumentNullException.ThrowIfNull(languages);
        StoreInputRules.Names(this, x => x.Names, languages, maxValueLength: null, tooLongCode: null);
        RuleFor(x => x.DefaultCapabilities)
            .Must(capabilities => ((StoreCapabilities)capabilities).IsValid())
            .WithErrorCode(StoresErrorCodes.Capabilities.Invalid);
    }
}

public sealed class CreateStoreCommandValidator : AbstractValidator<CreateStoreCommand>
{
    public CreateStoreCommandValidator(ISupportedLanguages languages)
    {
        ArgumentNullException.ThrowIfNull(languages);
        StoreInputRules.Currency(this, x => x.CurrencyCode);
        StoreInputRules.Language(this, x => x.SourceLanguage, languages);
        RuleFor(x => x.Name).NotNull().WithErrorCode(StoresErrorCodes.Profile.NameInvalid).Length(1, StoreProfile.MaxNameLength).WithErrorCode(StoresErrorCodes.Profile.NameInvalid);
        RuleFor(x => x.Description).MaximumLength(StoreProfile.MaxDescriptionLength).WithErrorCode(StoresErrorCodes.Profile.DescriptionTooLong);
    }
}

public sealed class SubmitStoreProfileCommandValidator : AbstractValidator<SubmitStoreProfileCommand>
{
    public SubmitStoreProfileCommandValidator(ISupportedLanguages languages)
    {
        ArgumentNullException.ThrowIfNull(languages);
        StoreInputRules.Language(this, x => x.SourceLanguage, languages);
        RuleFor(x => x.Name).NotNull().WithErrorCode(StoresErrorCodes.Profile.NameInvalid).Length(1, StoreProfile.MaxNameLength).WithErrorCode(StoresErrorCodes.Profile.NameInvalid);
        RuleFor(x => x.Description).MaximumLength(StoreProfile.MaxDescriptionLength).WithErrorCode(StoresErrorCodes.Profile.DescriptionTooLong);
    }
}

public sealed class SetStoreProfileCommandValidator : AbstractValidator<SetStoreProfileCommand>
{
    public SetStoreProfileCommandValidator(ISupportedLanguages languages)
    {
        ArgumentNullException.ThrowIfNull(languages);
        StoreInputRules.Language(this, x => x.SourceLanguage, languages);
        StoreInputRules.Names(this, x => x.Names, languages, StoreProfile.MaxNameLength, StoresErrorCodes.Profile.NameInvalid);
        StoreInputRules.Descriptions(this, x => x.Descriptions, languages, StoreProfile.MaxDescriptionLength, StoresErrorCodes.Profile.DescriptionTooLong);
    }
}

public sealed class ApproveStoreProfileCommandValidator : AbstractValidator<ApproveStoreProfileCommand>
{
    public ApproveStoreProfileCommandValidator(ISupportedLanguages languages)
    {
        ArgumentNullException.ThrowIfNull(languages);
        StoreInputRules.Names(this, x => x.Names, languages, StoreProfile.MaxNameLength, StoresErrorCodes.Profile.NameInvalid);
        StoreInputRules.Descriptions(this, x => x.Descriptions, languages, StoreProfile.MaxDescriptionLength, StoresErrorCodes.Profile.DescriptionTooLong);
    }
}

public sealed class RejectStoreProfileCommandValidator : AbstractValidator<RejectStoreProfileCommand>
{
    public RejectStoreProfileCommandValidator() =>
        RuleFor(x => x.Reason).NotNull().WithErrorCode(SharedKernelErrorCodes.Approval.ReasonRequired).Length(1, ApprovalReview.MaxReasonLength).WithErrorCode(SharedKernelErrorCodes.Approval.ReasonRequired);
}

public sealed class SuspendStoreCommandValidator : AbstractValidator<SuspendStoreCommand>
{
    public SuspendStoreCommandValidator() =>
        RuleFor(x => x.Reason).NotNull().WithErrorCode(StoresErrorCodes.Status.ReasonRequired).Length(1, Store.MaxReasonLength).WithErrorCode(StoresErrorCodes.Status.ReasonRequired);
}

public sealed class CloseStoreCommandValidator : AbstractValidator<CloseStoreCommand>
{
    public CloseStoreCommandValidator() =>
        RuleFor(x => x.Reason).NotNull().WithErrorCode(StoresErrorCodes.Status.ReasonRequired).Length(1, Store.MaxReasonLength).WithErrorCode(StoresErrorCodes.Status.ReasonRequired);
}

public sealed class SuspendStoreAndOwnerCommandValidator : AbstractValidator<SuspendStoreAndOwnerCommand>
{
    public SuspendStoreAndOwnerCommandValidator() =>
        RuleFor(x => x.Reason).NotNull().WithErrorCode(StoresErrorCodes.Status.ReasonRequired).Length(1, Store.MaxReasonLength).WithErrorCode(StoresErrorCodes.Status.ReasonRequired);
}

public sealed class RestoreStoreCommandValidator : AbstractValidator<RestoreStoreCommand>
{
    public RestoreStoreCommandValidator() =>
        RuleFor(x => x.Note).MaximumLength(Store.MaxReasonLength).WithErrorCode(StoresErrorCodes.Status.ReasonRequired);
}

public sealed class RestoreStoreAndOwnerCommandValidator : AbstractValidator<RestoreStoreAndOwnerCommand>
{
    public RestoreStoreAndOwnerCommandValidator() =>
        RuleFor(x => x.Note).MaximumLength(Store.MaxReasonLength).WithErrorCode(StoresErrorCodes.Status.ReasonRequired);
}

public sealed class ChangeStoreCapabilitiesCommandValidator : AbstractValidator<ChangeStoreCapabilitiesCommand>
{
    public ChangeStoreCapabilitiesCommandValidator() =>
        RuleFor(x => x.Capabilities)
            .Must(capabilities => ((StoreCapabilities)capabilities).IsValid())
            .WithErrorCode(StoresErrorCodes.Capabilities.Invalid);
}

public sealed class AddStoreMediaCommandValidator : AbstractValidator<AddStoreMediaCommand>
{
    public AddStoreMediaCommandValidator()
    {
        RuleFor(x => x.FileKey).NotNull().WithErrorCode(SharedKernelErrorCodes.Media.KeyInvalid).Length(1, MediaItem.MaxKeyLength).WithErrorCode(SharedKernelErrorCodes.Media.KeyInvalid);
        RuleFor(x => x.SortOrder).GreaterThanOrEqualTo(0);
    }
}

public sealed class UpdateStoreMediaCommandValidator : AbstractValidator<UpdateStoreMediaCommand>
{
    public UpdateStoreMediaCommandValidator()
    {
        RuleFor(x => x.FileKey).NotNull().WithErrorCode(SharedKernelErrorCodes.Media.KeyInvalid).Length(1, MediaItem.MaxKeyLength).WithErrorCode(SharedKernelErrorCodes.Media.KeyInvalid);
        RuleFor(x => x.SortOrder).GreaterThanOrEqualTo(0);
    }
}

public sealed class RejectStoreMediaCommandValidator : AbstractValidator<RejectStoreMediaCommand>
{
    public RejectStoreMediaCommandValidator() =>
        RuleFor(x => x.Reason).NotNull().WithErrorCode(SharedKernelErrorCodes.Approval.ReasonRequired).Length(1, ApprovalReview.MaxReasonLength).WithErrorCode(SharedKernelErrorCodes.Approval.ReasonRequired);
}

public sealed class ListStoresQueryValidator : AbstractValidator<ListStoresQuery>
{
    public ListStoresQueryValidator()
    {
        RuleFor(x => x.Status)
            .Must(status => string.IsNullOrWhiteSpace(status)
                || (Enum.TryParse<StoreStatus>(status, ignoreCase: true, out var parsed) && Enum.IsDefined(parsed)))
            .WithErrorCode(StoresErrorCodes.Status.Unknown);
        RuleFor(x => x.Number)
            .Must(number => string.IsNullOrWhiteSpace(number) || StoreNumber.Create(number.Trim().ToUpperInvariant()).IsSuccess)
            .WithErrorCode(StoresErrorCodes.StoreNumber.Invalid);
    }
}

public sealed class ChangeStoreCurrencyCommandValidator : AbstractValidator<ChangeStoreCurrencyCommand>
{
    public ChangeStoreCurrencyCommandValidator() => StoreInputRules.Currency(this, x => x.CurrencyCode);
}

public sealed class SetStoreDirectContactCommandValidator : AbstractValidator<SetStoreDirectContactCommand>
{
    public SetStoreDirectContactCommandValidator() =>
        RuleFor(x => x)
            .Must(command => (string.IsNullOrWhiteSpace(command.Phone) && string.IsNullOrWhiteSpace(command.Address))
                || DirectContact.Create(command.Phone, command.Address).IsSuccess)
            .WithErrorCode(StoresErrorCodes.Contact.Invalid)
            .WithState((_, _) => new Dictionary<string, string>(StringComparer.Ordinal)
            {
                ["max"] = DirectContact.MaxAddressLength.ToString(System.Globalization.CultureInfo.InvariantCulture),
            });
}

public sealed class SetStoreLocationCommandValidator : AbstractValidator<SetStoreLocationCommand>
{
    public SetStoreLocationCommandValidator() =>
        RuleFor(x => x)
            .Must(command => StoreLocations.From(command.Latitude, command.Longitude, command.Address).IsSuccess)
            .WithErrorCode(StoresErrorCodes.Location.Invalid)
            .OverridePropertyName("location");
}

public sealed class SetMyStoreLocationCommandValidator : AbstractValidator<SetMyStoreLocationCommand>
{
    public SetMyStoreLocationCommandValidator() =>
        RuleFor(x => x)
            .Must(command => StoreLocations.From(command.Latitude, command.Longitude, command.Address).IsSuccess)
            .WithErrorCode(StoresErrorCodes.Location.Invalid)
            .OverridePropertyName("location");
}

internal static class StoreInputRules
{
    public static bool IsValidSlug(string? slug)
    {
        var normalized = slug?.Trim().ToLowerInvariant() ?? string.Empty;
        return normalized.Length is >= StoreCategory.MinSlugLength and <= StoreCategory.MaxSlugLength
            && normalized.All(c => char.IsAsciiLetterLower(c) || char.IsAsciiDigit(c) || c == '-')
            && !normalized.StartsWith('-')
            && !normalized.EndsWith('-');
    }

    public static void Language<TMessage>(
        AbstractValidator<TMessage> validator,
        Expression<Func<TMessage, string?>> property,
        ISupportedLanguages languages) =>
        validator.RuleFor(property)
            .Must(language => LanguageCode.TryParse(language, out var parsed) && languages.IsSupported(parsed))
            .WithErrorCode(StoresErrorCodes.Profile.LanguageUnsupported);

    public static void Currency<TMessage>(AbstractValidator<TMessage> validator, Expression<Func<TMessage, string?>> property)
    {
        validator.RuleFor(property)
            .NotEmpty()
            .WithErrorCode(SharedKernelErrorCodes.Currency.Empty)
            .OverridePropertyName("currency");
        validator.RuleFor(property)
            .Must(code => string.IsNullOrWhiteSpace(code) || SouqSharm.SharedKernel.Primitives.Currency.FromCode(code).IsSuccess)
            .WithErrorCode(SharedKernelErrorCodes.Currency.NotSupported)
            .WithState((_, code) => new Dictionary<string, string>(StringComparer.Ordinal) { ["code"] = code ?? string.Empty })
            .OverridePropertyName("currency");
    }

    /// <summary>iso code → text: supported languages only, at least one real text, each within the cap when there is one.</summary>
    public static void Names<TMessage>(
        AbstractValidator<TMessage> validator,
        Expression<Func<TMessage, IReadOnlyDictionary<string, string>>> property,
        ISupportedLanguages languages,
        int? maxValueLength,
        string? tooLongCode)
    {
        validator.RuleFor(property)
            .Must(values => values is not null && values.Values.Any(value => !string.IsNullOrWhiteSpace(value)))
            .WithErrorCode(SharedKernelErrorCodes.LocalizedText.Empty);
        Localized(validator, property, languages, maxValueLength, tooLongCode);
    }

    /// <summary>Optional iso code → text: absent or empty means none; a present map follows the same rules as names.</summary>
    public static void Descriptions<TMessage>(
        AbstractValidator<TMessage> validator,
        Expression<Func<TMessage, IReadOnlyDictionary<string, string>?>> property,
        ISupportedLanguages languages,
        int maxValueLength,
        string tooLongCode)
    {
        validator.RuleFor(property)
            .Must(values => values is not { Count: > 0 } || values.Values.Any(value => !string.IsNullOrWhiteSpace(value)))
            .WithErrorCode(SharedKernelErrorCodes.LocalizedText.Empty);
        validator.RuleFor(property)
            .Must(values => values is null || values.Keys.All(iso => LanguageCode.TryParse(iso, out var parsed) && languages.IsSupported(parsed)))
            .WithErrorCode(StoresErrorCodes.Profile.LanguageUnsupported);
        validator.RuleFor(property)
            .Must(values => values is null || values.Values.All(value => value is null || value.Length <= maxValueLength))
            .WithErrorCode(tooLongCode)
            .WithState((_, _) => new Dictionary<string, string>(StringComparer.Ordinal)
            {
                ["max"] = maxValueLength.ToString(System.Globalization.CultureInfo.InvariantCulture),
            });
    }

    private static void Localized<TMessage>(
        AbstractValidator<TMessage> validator,
        Expression<Func<TMessage, IReadOnlyDictionary<string, string>>> property,
        ISupportedLanguages languages,
        int? maxValueLength,
        string? tooLongCode)
    {
        validator.RuleFor(property)
            .Must(values => values is null || values.Keys.All(iso => LanguageCode.TryParse(iso, out var parsed) && languages.IsSupported(parsed)))
            .WithErrorCode(StoresErrorCodes.Profile.LanguageUnsupported);
        if (maxValueLength is { } max && tooLongCode is not null)
        {
            validator.RuleFor(property)
                .Must(values => values is null || values.Values.All(value => value is null || value.Length <= max))
                .WithErrorCode(tooLongCode)
                .WithState((_, _) => new Dictionary<string, string>(StringComparer.Ordinal)
                {
                    ["max"] = max.ToString(System.Globalization.CultureInfo.InvariantCulture),
                });
        }
    }
}
