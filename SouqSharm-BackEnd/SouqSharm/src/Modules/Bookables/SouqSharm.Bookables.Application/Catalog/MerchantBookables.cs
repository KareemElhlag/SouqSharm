using SouqSharm.Bookables.Application.Abstractions;
using SouqSharm.Bookables.Application.Common;
using SouqSharm.Bookables.Domain.Catalog;
using SouqSharm.Bookables.Domain.Categories;
using SouqSharm.Bookables.Domain.Errors;
using SouqSharm.SharedKernel.Abstractions;
using SouqSharm.SharedKernel.Domain;
using SouqSharm.SharedKernel.Messaging;
using SouqSharm.SharedKernel.Paging;
using SouqSharm.SharedKernel.Primitives;
using SouqSharm.SharedKernel.Results;
using SouqSharm.SharedServices.Contracts.Storage;
using SouqSharm.Stores.Contracts;

namespace SouqSharm.Bookables.Application.Catalog;

internal sealed class CreateBookableHandler(
    IStoreDirectory stores,
    IBookableRepository bookables,
    IBookableCategoryRepository categories,
    IBookablesUnitOfWork unitOfWork,
    IClock clock,
    ISupportedLanguages languages) : ICommandHandler<CreateBookableCommand, Guid>
{
    public async Task<Result<Guid>> HandleAsync(CreateBookableCommand command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);

        var kind = BookableInput.Kind(command.Kind);
        if (kind.IsFailure)
        {
            return kind.Error;
        }

        var store = await MerchantScope.StoreAsync(stores, command.MerchantId, cancellationToken).ConfigureAwait(false);
        if (store.IsFailure)
        {
            return store.Error;
        }

        if (!store.Value.CanPublish(BookableInput.Capability(kind.Value)))
        {
            return BookableErrors.CapabilityNotAllowed;
        }

        var category = await Terms.CategoryAsync(categories, command.CategoryId, kind.Value, null, cancellationToken).ConfigureAwait(false);
        if (category.IsFailure)
        {
            return category.Error;
        }

        var language = BookableInput.Language(command.SourceLanguage, languages);
        if (language.IsFailure)
        {
            return language.Error;
        }

        var terms = Terms.Read(language.Value, command.Name, command.Description, command.Highlights, command.Price, command.PriceUnit,
            command.DeliveryMode, command.Latitude, command.Longitude, command.AreaCode, store.Value);
        if (terms.IsFailure)
        {
            return terms.Error;
        }

        var details = BookableInput.Details(kind.Value, command.DetailsJson, languages);
        if (details.IsFailure)
        {
            return details.Error;
        }

        var (content, price, unit, mode, location) = terms.Value;
        var created = Bookable.Create(store.Value.StoreId, kind.Value, category.Value.Id, content, price, unit, command.DurationMinutes, mode, location,
            details.Value, command.MerchantId, clock.UtcNow);
        if (created.IsFailure)
        {
            return created.Error;
        }

        bookables.Add(created.Value);
        await unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return created.Value.Id.Value;
    }
}

internal sealed class UpdateBookableHandler(
    IStoreDirectory stores,
    IBookableRepository bookables,
    IBookableCategoryRepository categories,
    IBookablesUnitOfWork unitOfWork,
    IClock clock) : ICommandHandler<UpdateBookableCommand>
{
    public async Task<Result> HandleAsync(UpdateBookableCommand command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);

        var scope = await MerchantScope.BookableAsync(stores, bookables, command.MerchantId, command.Kind, command.BookableId, cancellationToken).ConfigureAwait(false);
        if (scope.IsFailure)
        {
            return scope.Error;
        }

        var (store, bookable) = scope.Value;
        var category = await Terms.CategoryAsync(categories, command.CategoryId, bookable.Kind, bookable.CategoryId, cancellationToken).ConfigureAwait(false);
        if (category.IsFailure)
        {
            return category.Error;
        }

        var terms = Terms.Read(bookable.Content.SourceLanguage, command.Name, command.Description, command.Highlights, command.Price, command.PriceUnit,
            command.DeliveryMode, command.Latitude, command.Longitude, command.AreaCode, store);
        if (terms.IsFailure)
        {
            return terms.Error;
        }

        var (content, price, unit, mode, location) = terms.Value;
        var updated = bookable.Update(category.Value.Id, content, price, unit, command.DurationMinutes, mode, location, clock.UtcNow);
        if (updated.IsFailure)
        {
            return updated;
        }

        await unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return Result.Success();
    }
}

/// <summary>Reads the merchant's fields into domain values and checks the category (same kind, active).</summary>
internal static class Terms
{
    public static Result<(BookableContent Content, Money Price, PriceUnit Unit, DeliveryMode Mode, BookableLocation? Location)> Read(
        LanguageCode language,
        string? name,
        string? description,
        IReadOnlyList<string>? highlights,
        decimal price,
        string? priceUnit,
        string? deliveryMode,
        decimal? latitude,
        decimal? longitude,
        string? areaCode,
        StoreInfo store)
    {
        var content = BookableInput.Content(language, name, description, highlights);
        if (content.IsFailure)
        {
            return content.Error;
        }

        var money = BookableInput.Price(price, store, "price");
        if (money.IsFailure)
        {
            return money.Error;
        }

        var unit = BookableInput.PriceUnit(priceUnit);
        if (unit.IsFailure)
        {
            return unit.Error;
        }

        var mode = BookableInput.DeliveryMode(deliveryMode);
        if (mode.IsFailure)
        {
            return mode.Error;
        }

        var location = BookableInput.Location(latitude, longitude, areaCode);
        if (location.IsFailure)
        {
            return location.Error;
        }

        return (content.Value, money.Value, unit.Value, mode.Value, location.Value);
    }

    /// <param name="current">The item's category today: still accepted when it was turned off since.</param>
    public static async Task<Result<BookableCategory>> CategoryAsync(
        IBookableCategoryRepository categories,
        Guid categoryId,
        BookableKind kind,
        BookableCategoryId? current,
        CancellationToken cancellationToken)
    {
        var category = await categories.GetByIdAsync(new BookableCategoryId(categoryId), cancellationToken).ConfigureAwait(false);
        if (category is null)
        {
            return BookableErrors.CategoryNotFound.ForField("categoryId");
        }

        if (category.Kind != kind)
        {
            return BookableErrors.CategoryKindMismatch.ForField("categoryId");
        }

        if (!category.IsActive && category.Id != current)
        {
            return BookableErrors.CategoryInactive.ForField("categoryId");
        }

        return category;
    }
}

/// <summary>Loads the merchant's item, applies one change, saves.</summary>
internal abstract class MerchantBookableChangeHandler<TCommand>(IStoreDirectory stores, IBookableRepository bookables, IBookablesUnitOfWork unitOfWork)
    : ICommandHandler<TCommand>
    where TCommand : ICommand
{
    public async Task<Result> HandleAsync(TCommand command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);

        var (merchantId, kind, bookableId) = Target(command);
        var scope = await MerchantScope.BookableAsync(stores, bookables, merchantId, kind, bookableId, cancellationToken).ConfigureAwait(false);
        if (scope.IsFailure)
        {
            return scope.Error;
        }

        var changed = Change(scope.Value.Store, scope.Value.Bookable, command);
        if (changed.IsFailure)
        {
            return changed;
        }

        await unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return Result.Success();
    }

    protected abstract (Guid MerchantId, string Kind, Guid BookableId) Target(TCommand command);

    protected abstract Result Change(StoreInfo store, Bookable bookable, TCommand command);
}

internal sealed class ChangeBookableDetailsHandler(IStoreDirectory stores, IBookableRepository bookables, IBookablesUnitOfWork unitOfWork, IClock clock, ISupportedLanguages languages)
    : MerchantBookableChangeHandler<ChangeBookableDetailsCommand>(stores, bookables, unitOfWork)
{
    protected override (Guid MerchantId, string Kind, Guid BookableId) Target(ChangeBookableDetailsCommand command) => (command.MerchantId, command.Kind, command.BookableId);

    protected override Result Change(StoreInfo store, Bookable bookable, ChangeBookableDetailsCommand command)
    {
        var details = BookableInput.Details(bookable.Kind, command.DetailsJson, languages);
        return details.IsFailure ? details.Error : bookable.ChangeDetails(details.Value, clock.UtcNow);
    }
}

internal sealed class ArchiveBookableHandler(IStoreDirectory stores, IBookableRepository bookables, IBookablesUnitOfWork unitOfWork, IClock clock)
    : MerchantBookableChangeHandler<ArchiveBookableCommand>(stores, bookables, unitOfWork)
{
    protected override (Guid MerchantId, string Kind, Guid BookableId) Target(ArchiveBookableCommand command) => (command.MerchantId, command.Kind, command.BookableId);

    protected override Result Change(StoreInfo store, Bookable bookable, ArchiveBookableCommand command) => bookable.Archive(clock.UtcNow);
}

internal sealed class UnarchiveBookableHandler(IStoreDirectory stores, IBookableRepository bookables, IBookablesUnitOfWork unitOfWork, IClock clock)
    : MerchantBookableChangeHandler<UnarchiveBookableCommand>(stores, bookables, unitOfWork)
{
    protected override (Guid MerchantId, string Kind, Guid BookableId) Target(UnarchiveBookableCommand command) => (command.MerchantId, command.Kind, command.BookableId);

    protected override Result Change(StoreInfo store, Bookable bookable, UnarchiveBookableCommand command) => bookable.Unarchive(clock.UtcNow);
}

/// <summary>Adds a photo from an upload (purpose "bookable-media"): the upload is claimed for the merchant first.</summary>
internal sealed class AddBookableMediaHandler(IStoreDirectory stores, IBookableRepository bookables, IBookablesUnitOfWork unitOfWork, IStoredObjects files, IClock clock)
    : ICommandHandler<AddBookableMediaCommand>
{
    public async Task<Result> HandleAsync(AddBookableMediaCommand command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        var scope = await MerchantScope.BookableAsync(stores, bookables, command.MerchantId, command.Kind, command.BookableId, cancellationToken).ConfigureAwait(false);
        if (scope.IsFailure)
        {
            return scope.Error;
        }

        var kind = string.Equals(command.MediaKind?.Trim(), "panorama360", StringComparison.OrdinalIgnoreCase) ? MediaKind.Panorama360 : MediaKind.Image;
        var item = MediaItem.Create(command.FileKey, kind, command.SortOrder);
        if (item.IsFailure)
        {
            return item.Error.ForField("fileKey");
        }

        var before = BookableFiles.Keys(scope.Value.Bookable);
        var added = scope.Value.Bookable.AddMedia(item.Value, scope.Value.Store.Allows360Media, clock.UtcNow);
        if (added.IsFailure)
        {
            return added;
        }

        var claimed = await files.ClaimAsync(item.Value.FileKey, command.MerchantId, StoragePurposes.BookableMedia, cancellationToken).ConfigureAwait(false);
        if (claimed.IsFailure)
        {
            return claimed.Error.ForField("fileKey");
        }

        await unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        await BookableFiles.ReleaseRemovedAsync(files, before, scope.Value.Bookable, cancellationToken).ConfigureAwait(false);
        return Result.Success();
    }
}

internal sealed class RemoveBookableMediaHandler(IStoreDirectory stores, IBookableRepository bookables, IBookablesUnitOfWork unitOfWork, IStoredObjects files, IClock clock)
    : ICommandHandler<RemoveBookableMediaCommand>
{
    public async Task<Result> HandleAsync(RemoveBookableMediaCommand command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        var scope = await MerchantScope.BookableAsync(stores, bookables, command.MerchantId, command.Kind, command.BookableId, cancellationToken).ConfigureAwait(false);
        if (scope.IsFailure)
        {
            return scope.Error;
        }

        var before = BookableFiles.Keys(scope.Value.Bookable);
        var removed = scope.Value.Bookable.RemoveMedia(command.FileKey?.Trim() ?? string.Empty, clock.UtcNow);
        if (removed.IsFailure)
        {
            return removed;
        }

        await unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        await BookableFiles.ReleaseRemovedAsync(files, before, scope.Value.Bookable, cancellationToken).ConfigureAwait(false);
        return Result.Success();
    }
}

internal static class BookableFiles
{
    public static IReadOnlyCollection<string> Keys(Bookable bookable) => bookable.Media.Select(m => m.FileKey).ToHashSet(StringComparer.Ordinal);

    public static Task ReleaseRemovedAsync(IStoredObjects files, IReadOnlyCollection<string> before, Bookable bookable, CancellationToken cancellationToken)
    {
        var now = Keys(bookable);
        var removed = before.Where(k => !now.Contains(k)).ToList();
        return removed.Count == 0 ? Task.CompletedTask : files.ReleaseAsync(removed, cancellationToken);
    }
}

internal sealed class GetMyBookableHandler(IStoreDirectory stores, IBookableRepository bookables, IStoredObjects files) : IQueryHandler<GetMyBookableQuery, BookableResponse>
{
    public async Task<Result<BookableResponse>> HandleAsync(GetMyBookableQuery query, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        var scope = await MerchantScope.BookableAsync(stores, bookables, query.MerchantId, query.Kind, query.BookableId, cancellationToken).ConfigureAwait(false);
        return scope.IsFailure
            ? Result.Failure<BookableResponse>(scope.Error)
            : BookableViews.Full(scope.Value.Bookable, files.ReadUrls(BookableFiles.Keys(scope.Value.Bookable)));
    }
}

internal sealed class ListMyBookablesHandler(IStoreDirectory stores, IBookableQueries queries) : IQueryHandler<ListMyBookablesQuery, PagedList<BookableListItem>>
{
    public async Task<Result<PagedList<BookableListItem>>> HandleAsync(ListMyBookablesQuery query, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);

        var kind = BookableInput.Kind(query.Kind);
        if (kind.IsFailure)
        {
            return Result.Failure<PagedList<BookableListItem>>(kind.Error);
        }

        var store = await MerchantScope.StoreAsync(stores, query.MerchantId, cancellationToken).ConfigureAwait(false);
        if (store.IsFailure)
        {
            return Result.Failure<PagedList<BookableListItem>>(store.Error);
        }

        return await queries.ListForStoreAsync(store.Value.StoreId, kind.Value, query.State, new PageRequest(query.Page, query.PageSize), cancellationToken).ConfigureAwait(false);
    }
}

internal static class BookableViews
{
    public static BookableResponse Full(Bookable bookable, IReadOnlyDictionary<string, string>? urls = null) => new(
        bookable.Id.Value,
        bookable.StoreId,
        BookableInput.Name(bookable.Kind),
        bookable.CategoryId.Value,
        bookable.Content.SourceLanguage.ToIsoCode(),
        BookableInput.ToIso(bookable.Content.Name)!,
        BookableInput.ToIso(bookable.Content.Description),
        bookable.Content.Highlights.Select(h => BookableInput.ToIso(h)!).ToList(),
        bookable.Price.Amount,
        bookable.Price.Currency.Code,
        bookable.PriceUnit.ToString(),
        bookable.DurationMinutes,
        bookable.DeliveryMode.ToString(),
        bookable.Location is { } location ? new LocationResponse(location.Latitude, location.Longitude, location.AreaCode) : null,
        BookableInput.DetailsJsonElement(bookable.Details),
        bookable.DetailsVersion,
        bookable.Media.OrderBy(m => m.SortOrder).Select(m => new BookableMediaResponse(m.FileKey, BookableInput.Media(m.Kind), m.SortOrder, urls?.GetValueOrDefault(m.FileKey))).ToList(),
        bookable.Approval.State.ToString(),
        bookable.Approval.State == ApprovalState.Rejected ? bookable.Approval.LastReview?.Reason : null,
        bookable.IsArchived,
        bookable.Version);
}
