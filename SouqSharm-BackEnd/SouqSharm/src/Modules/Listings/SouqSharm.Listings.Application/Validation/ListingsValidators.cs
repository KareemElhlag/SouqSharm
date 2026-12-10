using System.Globalization;
using System.Linq.Expressions;
using FluentValidation;
using SouqSharm.Listings.Application.Categories;
using SouqSharm.Listings.Application.Offers;
using SouqSharm.Listings.Application.Products;
using SouqSharm.Listings.Application.Stock;
using SouqSharm.Listings.Domain.Categories;
using SouqSharm.Listings.Domain.Errors;
using SouqSharm.Listings.Domain.Products;
using SouqSharm.SharedKernel.Domain;
using SouqSharm.SharedKernel.Errors;
using SouqSharm.SharedKernel.Primitives;

namespace SouqSharm.Listings.Application.Validation;

// Request shape only, mirroring what the handlers/domain already refuse, with the same catalog codes.
// Existence, ownership, approval state, overlap and stock levels stay in the handlers/domain.

public sealed class CreateProductCategoryCommandValidator : AbstractValidator<CreateProductCategoryCommand>
{
    public CreateProductCategoryCommandValidator(ISupportedLanguages languages)
    {
        ArgumentNullException.ThrowIfNull(languages);
        RuleFor(x => x.Slug).Must(ListingInputRules.IsValidSlug).WithErrorCode(ListingsErrorCodes.Category.SlugInvalid);
        ListingInputRules.Names(this, x => x.Names, languages, maxValueLength: null, tooLongCode: null);
    }
}

public sealed class UpdateProductCategoryCommandValidator : AbstractValidator<UpdateProductCategoryCommand>
{
    public UpdateProductCategoryCommandValidator(ISupportedLanguages languages)
    {
        ArgumentNullException.ThrowIfNull(languages);
        ListingInputRules.Names(this, x => x.Names, languages, maxValueLength: null, tooLongCode: null);
    }
}

public sealed class CreateProductCommandValidator : AbstractValidator<CreateProductCommand>
{
    public CreateProductCommandValidator(ISupportedLanguages languages)
    {
        ArgumentNullException.ThrowIfNull(languages);
        ListingInputRules.Language(this, x => x.SourceLanguage, languages);
        ListingInputRules.ProductTexts(this, x => x.Name, x => x.Description, x => x.Features);
        RuleFor(x => x.Price).GreaterThan(0m).WithErrorCode(ListingsErrorCodes.Product.PriceInvalid);
        ListingInputRules.Barcode(this, x => x.Barcode);
        ListingInputRules.Sku(this, x => x.Sku);
        RuleFor(x => x.InitialStock).GreaterThanOrEqualTo(0).WithErrorCode(ListingsErrorCodes.Stock.QuantityInvalid);
    }
}

public sealed class UpdateProductCommandValidator : AbstractValidator<UpdateProductCommand>
{
    public UpdateProductCommandValidator()
    {
        ListingInputRules.ProductTexts(this, x => x.Name, x => x.Description, x => x.Features);
        RuleFor(x => x.Price).GreaterThan(0m).WithErrorCode(ListingsErrorCodes.Product.PriceInvalid);
        ListingInputRules.Barcode(this, x => x.Barcode);
        ListingInputRules.Sku(this, x => x.Sku);
    }
}

public sealed class AddVariantCommandValidator : AbstractValidator<AddVariantCommand>
{
    public AddVariantCommandValidator()
    {
        ListingInputRules.VariantOptions(this, x => x.Color, x => x.Size);
        ListingInputRules.Sku(this, x => x.Sku);
        RuleFor(x => x.InitialStock).GreaterThanOrEqualTo(0).WithErrorCode(ListingsErrorCodes.Stock.QuantityInvalid);
    }
}

public sealed class UpdateVariantCommandValidator : AbstractValidator<UpdateVariantCommand>
{
    public UpdateVariantCommandValidator()
    {
        ListingInputRules.VariantOptions(this, x => x.Color, x => x.Size);
        ListingInputRules.Sku(this, x => x.Sku);
    }
}

public sealed class AddExtraCommandValidator : AbstractValidator<AddExtraCommand>
{
    public AddExtraCommandValidator()
    {
        RuleFor(x => x.Name).NotNull().WithErrorCode(ListingsErrorCodes.Extra.NameInvalid).Length(1, ProductExtra.MaxNameLength).WithErrorCode(ListingsErrorCodes.Extra.NameInvalid);
        RuleFor(x => x.Price).GreaterThanOrEqualTo(0m).WithErrorCode(ListingsErrorCodes.Extra.PriceInvalid);
    }
}

public sealed class UpdateExtraCommandValidator : AbstractValidator<UpdateExtraCommand>
{
    public UpdateExtraCommandValidator()
    {
        RuleFor(x => x.Name).NotNull().WithErrorCode(ListingsErrorCodes.Extra.NameInvalid).Length(1, ProductExtra.MaxNameLength).WithErrorCode(ListingsErrorCodes.Extra.NameInvalid);
        RuleFor(x => x.Price).GreaterThanOrEqualTo(0m).WithErrorCode(ListingsErrorCodes.Extra.PriceInvalid);
    }
}

public sealed class AddProductMediaCommandValidator : AbstractValidator<AddProductMediaCommand>
{
    public AddProductMediaCommandValidator()
    {
        RuleFor(x => x.FileKey).NotNull().WithErrorCode(SharedKernelErrorCodes.Media.KeyInvalid).Length(1, MediaItem.MaxKeyLength).WithErrorCode(SharedKernelErrorCodes.Media.KeyInvalid);
        RuleFor(x => x.SortOrder).GreaterThanOrEqualTo(0);
    }
}

public sealed class ApproveProductCommandValidator : AbstractValidator<ApproveProductCommand>
{
    public ApproveProductCommandValidator(ISupportedLanguages languages)
    {
        ArgumentNullException.ThrowIfNull(languages);
        ListingInputRules.Names(this, x => x.Names, languages, ProductContent.MaxNameLength, ListingsErrorCodes.Product.NameInvalid);
        ListingInputRules.Descriptions(this, x => x.Descriptions, languages, ProductContent.MaxDescriptionLength, ListingsErrorCodes.Product.DescriptionTooLong);
        RuleFor(x => x.Features)
            .Must(features => features is null
                || (features.Count <= ProductContent.MaxFeatures
                    && features.All(feature => feature is not null
                        && feature.Keys.All(iso => LanguageCode.TryParse(iso, out var parsed) && languages.IsSupported(parsed))
                        && feature.Values.All(value => value is null || value.Length <= ProductContent.MaxFeatureLength))))
            .WithErrorCode(ListingsErrorCodes.Product.FeatureInvalid)
            .WithState((_, _) => new Dictionary<string, string>(StringComparer.Ordinal)
            {
                ["max"] = ProductContent.MaxFeatureLength.ToString(CultureInfo.InvariantCulture),
                ["count"] = ProductContent.MaxFeatures.ToString(CultureInfo.InvariantCulture),
            });
    }
}

public sealed class RejectProductCommandValidator : AbstractValidator<RejectProductCommand>
{
    public RejectProductCommandValidator() =>
        RuleFor(x => x.Reason).NotNull().WithErrorCode(SharedKernelErrorCodes.Approval.ReasonRequired).Length(1, ApprovalReview.MaxReasonLength).WithErrorCode(SharedKernelErrorCodes.Approval.ReasonRequired);
}

public sealed class CreateOfferCommandValidator : AbstractValidator<CreateOfferCommand>
{
    public CreateOfferCommandValidator() => ListingInputRules.Offer(this, x => x.Kind, x => x.Value, x => x.StartsAtUtc, x => x.EndsAtUtc);
}

public sealed class ChangeOfferCommandValidator : AbstractValidator<ChangeOfferCommand>
{
    public ChangeOfferCommandValidator() => ListingInputRules.Offer(this, x => x.Kind, x => x.Value, x => x.StartsAtUtc, x => x.EndsAtUtc);
}

public sealed class RejectOfferCommandValidator : AbstractValidator<RejectOfferCommand>
{
    public RejectOfferCommandValidator() =>
        RuleFor(x => x.Reason).NotNull().WithErrorCode(SharedKernelErrorCodes.Approval.ReasonRequired).Length(1, ApprovalReview.MaxReasonLength).WithErrorCode(SharedKernelErrorCodes.Approval.ReasonRequired);
}

public sealed class ListAllOffersQueryValidator : AbstractValidator<ListAllOffersQuery>
{
    public ListAllOffersQueryValidator() =>
        RuleFor(x => x.State).Must(state => ListingInputRules.IsValidState(state, "Cancelled")).WithErrorCode(SharedKernelErrorCodes.Validation.Invalid);
}

public sealed class ListAllProductsQueryValidator : AbstractValidator<ListAllProductsQuery>
{
    public ListAllProductsQueryValidator() =>
        RuleFor(x => x.State).Must(state => ListingInputRules.IsValidState(state, "Archived")).WithErrorCode(SharedKernelErrorCodes.Validation.Invalid);
}

public sealed class ImportStockFileCommandValidator : AbstractValidator<ImportStockFileCommand>
{
    public ImportStockFileCommandValidator() =>
        RuleFor(x => x.Content).NotEmpty().WithErrorCode(ListingsErrorCodes.Stock.NoLines);
}

public sealed class SyncInventoryCommandValidator : AbstractValidator<SyncInventoryCommand>
{
    public SyncInventoryCommandValidator() => RuleFor(x => x.SourceName).NotEmpty();
}

public sealed class UpdateStockCommandValidator : AbstractValidator<UpdateStockCommand>
{
    public UpdateStockCommandValidator()
    {
        RuleFor(x => x.Lines)
            .Must(lines => lines is { Count: > 0 })
            .WithErrorCode(ListingsErrorCodes.Stock.NoLines);
        RuleFor(x => x.Source)
            .Must(source => Enum.IsDefined(source) && source is not (StockSource.Order or StockSource.OrderCancelled))
            .WithErrorCode(SharedKernelErrorCodes.Validation.Invalid);
        RuleFor(x => x)
            .Must(command => command.MerchantId is not null || command.StoreId is not null)
            .WithErrorCode(SharedKernelErrorCodes.Validation.Invalid)
            .OverridePropertyName("storeId");
        RuleFor(x => x.Lines)
            .Must(lines => lines is null || lines.All(line => line is not null
                && Enum.IsDefined(line.Mode)
                && (line.Mode != StockChangeMode.Set || line.Quantity >= 0)))
            .WithErrorCode(ListingsErrorCodes.Stock.QuantityInvalid);
    }
}

internal static class ListingInputRules
{
    public static bool IsValidSlug(string? slug)
    {
        var normalized = slug?.Trim().ToLowerInvariant() ?? string.Empty;
        return normalized.Length is >= ProductCategory.MinSlugLength and <= ProductCategory.MaxSlugLength
            && normalized.All(c => char.IsAsciiLetterLower(c) || char.IsAsciiDigit(c) || c == '-')
            && !normalized.StartsWith('-')
            && !normalized.EndsWith('-');
    }

    /// <summary>Empty means any state; otherwise an approval state or the module's extra list state (Archived/Cancelled).</summary>
    public static bool IsValidState(string? state, string extra) =>
        string.IsNullOrWhiteSpace(state)
        || string.Equals(state.Trim(), extra, StringComparison.OrdinalIgnoreCase)
        || (Enum.TryParse<ApprovalState>(state.Trim(), ignoreCase: true, out var parsed) && Enum.IsDefined(parsed));

    public static void Language<TMessage>(
        AbstractValidator<TMessage> validator,
        Expression<Func<TMessage, string?>> property,
        ISupportedLanguages languages) =>
        validator.RuleFor(property)
            .Must(language => LanguageCode.TryParse(language, out var parsed) && languages.IsSupported(parsed))
            .WithErrorCode(ListingsErrorCodes.Product.LanguageUnsupported);

    public static void ProductTexts<TMessage>(
        AbstractValidator<TMessage> validator,
        Expression<Func<TMessage, string>> name,
        Expression<Func<TMessage, string?>> description,
        Expression<Func<TMessage, IReadOnlyList<string>?>> features)
    {
        validator.RuleFor(name).NotNull().WithErrorCode(ListingsErrorCodes.Product.NameInvalid).Length(1, ProductContent.MaxNameLength).WithErrorCode(ListingsErrorCodes.Product.NameInvalid);
        validator.RuleFor(description).MaximumLength(ProductContent.MaxDescriptionLength).WithErrorCode(ListingsErrorCodes.Product.DescriptionTooLong);
        validator.RuleFor(features)
            .Must(list => list is null
                || (list.Count(feature => !string.IsNullOrWhiteSpace(feature)) <= ProductContent.MaxFeatures
                    && list.All(feature => feature is null || feature.Trim().Length <= ProductContent.MaxFeatureLength)))
            .WithErrorCode(ListingsErrorCodes.Product.FeatureInvalid)
            .WithState((_, _) => new Dictionary<string, string>(StringComparer.Ordinal)
            {
                ["max"] = ProductContent.MaxFeatureLength.ToString(CultureInfo.InvariantCulture),
                ["count"] = ProductContent.MaxFeatures.ToString(CultureInfo.InvariantCulture),
            });
    }

    public static void VariantOptions<TMessage>(
        AbstractValidator<TMessage> validator,
        Expression<Func<TMessage, string?>> color,
        Expression<Func<TMessage, string?>> size)
    {
        var sizeOf = size.Compile();
        validator.RuleFor(color)
            .Must((message, colorValue) => !string.IsNullOrWhiteSpace(colorValue) || !string.IsNullOrWhiteSpace(sizeOf(message)))
            .WithErrorCode(ListingsErrorCodes.Variant.OptionRequired)
            .WithState((_, _) => new Dictionary<string, string>(StringComparer.Ordinal)
            {
                ["max"] = ProductVariant.MaxOptionLength.ToString(CultureInfo.InvariantCulture),
            });
        validator.RuleFor(color).MaximumLength(ProductVariant.MaxOptionLength).WithErrorCode(ListingsErrorCodes.Variant.OptionRequired);
        validator.RuleFor(size).MaximumLength(ProductVariant.MaxOptionLength).WithErrorCode(ListingsErrorCodes.Variant.OptionRequired);
    }

    public static void Barcode<TMessage>(AbstractValidator<TMessage> validator, Expression<Func<TMessage, string?>> property) =>
        validator.RuleFor(property)
            .Must(value => string.IsNullOrWhiteSpace(value) || SouqSharm.Listings.Domain.Products.Barcode.Create(value).IsSuccess)
            .WithErrorCode(ListingsErrorCodes.Barcode.Invalid);

    public static void Sku<TMessage>(AbstractValidator<TMessage> validator, Expression<Func<TMessage, string?>> property) =>
        validator.RuleFor(property)
            .Must(value => string.IsNullOrWhiteSpace(value) || SouqSharm.Listings.Domain.Products.Sku.Create(value).IsSuccess)
            .WithErrorCode(ListingsErrorCodes.Sku.Invalid)
            .WithState((_, _) => new Dictionary<string, string>(StringComparer.Ordinal)
            {
                ["max"] = SouqSharm.Listings.Domain.Products.Sku.MaxLength.ToString(CultureInfo.InvariantCulture),
            });

    public static void Offer<TMessage>(
        AbstractValidator<TMessage> validator,
        Expression<Func<TMessage, string>> kind,
        Expression<Func<TMessage, decimal>> value,
        Expression<Func<TMessage, DateTimeOffset>> startsAt,
        Expression<Func<TMessage, DateTimeOffset>> endsAt)
    {
        var kindOf = kind.Compile();
        validator.RuleFor(kind)
            .Must(text => text?.Trim().ToUpperInvariant() is "PERCENT" or "FIXED")
            .WithErrorCode(ListingsErrorCodes.Offer.ValueInvalid);
        validator.RuleFor(value)
            .Must((message, amount) => kindOf(message)?.Trim().ToUpperInvariant() switch
            {
                "PERCENT" => amount is >= 1m and <= 99m,
                "FIXED" => amount > 0m,
                _ => true,
            })
            .WithErrorCode(ListingsErrorCodes.Offer.ValueInvalid);
        var startsOf = startsAt.Compile();
        validator.RuleFor(endsAt)
            .Must((message, ends) => ends > startsOf(message))
            .WithErrorCode(ListingsErrorCodes.Offer.PeriodInvalid);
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
        validator.RuleFor(property)
            .Must(values => values is null || values.Keys.All(iso => LanguageCode.TryParse(iso, out var parsed) && languages.IsSupported(parsed)))
            .WithErrorCode(ListingsErrorCodes.Product.LanguageUnsupported);
        if (maxValueLength is { } max && tooLongCode is not null)
        {
            validator.RuleFor(property)
                .Must(values => values is null || values.Values.All(value => value is null || value.Length <= max))
                .WithErrorCode(tooLongCode)
                .WithState((_, _) => new Dictionary<string, string>(StringComparer.Ordinal)
                {
                    ["max"] = max.ToString(CultureInfo.InvariantCulture),
                });
        }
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
            .WithErrorCode(ListingsErrorCodes.Product.LanguageUnsupported);
        validator.RuleFor(property)
            .Must(values => values is null || values.Values.All(value => value is null || value.Length <= maxValueLength))
            .WithErrorCode(tooLongCode)
            .WithState((_, _) => new Dictionary<string, string>(StringComparer.Ordinal)
            {
                ["max"] = maxValueLength.ToString(CultureInfo.InvariantCulture),
            });
    }
}
