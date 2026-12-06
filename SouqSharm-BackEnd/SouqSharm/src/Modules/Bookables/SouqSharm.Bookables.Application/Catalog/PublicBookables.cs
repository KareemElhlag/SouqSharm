using System.Text.Json;
using SouqSharm.Bookables.Application.Abstractions;
using SouqSharm.Bookables.Application.Common;
using SouqSharm.Bookables.Contracts;
using SouqSharm.Bookables.Domain.Catalog;
using SouqSharm.Bookables.Domain.Categories;
using SouqSharm.Bookables.Domain.Errors;
using SouqSharm.SharedKernel.Domain;
using SouqSharm.SharedKernel.Messaging;
using SouqSharm.SharedKernel.Paging;
using SouqSharm.SharedKernel.Results;
using SouqSharm.SharedServices.Contracts.Storage;
using SouqSharm.Stores.Contracts;

namespace SouqSharm.Bookables.Application.Catalog;

/// <summary>
/// GET api/{kind}: approved items of stores that can publish the kind, filtered by category (with its sub-categories),
/// store, text, price, max duration, delivery mode, area and (courses) start date; sorted "newest", "price" or "-price".
/// </summary>
public sealed record BrowseBookablesQuery(
    string Kind,
    Guid? CategoryId,
    Guid? StoreId,
    string? Search,
    decimal? MinPrice,
    decimal? MaxPrice,
    int? MaxDurationMinutes,
    string? DeliveryMode,
    string? Area,
    DateOnly? StartsFrom,
    string? Sort,
    int Page = 1,
    int PageSize = 20) : IQuery<PagedList<PublicBookableItem>>;

/// <summary>GET api/{kind}/{id}: a visible item as customers see it.</summary>
public sealed record GetPublicBookableQuery(string Kind, Guid BookableId) : IQuery<PublicBookableResponse>;

public sealed record PublicBookableItem(
    Guid Id,
    Guid StoreId,
    Guid CategoryId,
    IReadOnlyDictionary<string, string> Name,
    decimal Price,
    string Currency,
    string PriceUnit,
    int? DurationMinutes,
    string DeliveryMode,
    string? AreaCode,
    string? ImageUrl);

public sealed record PublicBookableResponse(
    Guid Id,
    Guid StoreId,
    string Kind,
    Guid CategoryId,
    IReadOnlyDictionary<string, string> Name,
    IReadOnlyDictionary<string, string>? Description,
    IReadOnlyList<IReadOnlyDictionary<string, string>> Highlights,
    decimal Price,
    string Currency,
    string PriceUnit,
    int? DurationMinutes,
    string DeliveryMode,
    LocationResponse? Location,
    JsonElement Details,
    IReadOnlyList<PublicMediaView> Media);

public sealed record PublicMediaView(string Kind, int SortOrder, string? Url);

internal sealed class BrowseBookablesHandler(
    IBookableQueries queries,
    IBookableCategoryRepository categories,
    IStoreSellingIndex selling,
    IStoredObjects files) : IQueryHandler<BrowseBookablesQuery, PagedList<PublicBookableItem>>
{
    public async Task<Result<PagedList<PublicBookableItem>>> HandleAsync(BrowseBookablesQuery query, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);

        var kind = BookableInput.Kind(query.Kind);
        if (kind.IsFailure)
        {
            return Result.Failure<PagedList<PublicBookableItem>>(kind.Error);
        }

        DeliveryMode? mode = null;
        if (!string.IsNullOrWhiteSpace(query.DeliveryMode))
        {
            var parsed = BookableInput.DeliveryMode(query.DeliveryMode);
            if (parsed.IsFailure)
            {
                return Result.Failure<PagedList<PublicBookableItem>>(parsed.Error);
            }

            mode = parsed.Value;
        }

        IReadOnlyCollection<BookableCategoryId> categoryIds = [];
        if (query.CategoryId is { } categoryId)
        {
            var all = await categories.ListAsync(kind.Value, cancellationToken).ConfigureAwait(false);
            categoryIds = CategoryTree.WithDescendants(all, new BookableCategoryId(categoryId));
        }

        var search = query.Search?.Trim().ToLowerInvariant();
        var filter = new BookableFilter(
            kind.Value,
            categoryIds,
            query.StoreId,
            string.IsNullOrEmpty(search) ? null : search[..Math.Min(search.Length, 100)],
            query.MinPrice,
            query.MaxPrice,
            query.MaxDurationMinutes,
            mode,
            string.IsNullOrWhiteSpace(query.Area) ? null : query.Area.Trim().ToLowerInvariant(),
            kind.Value == BookableKind.Course ? query.StartsFrom : null,
            query.Sort?.Trim().ToLowerInvariant(),
            await selling.ListStoresThatCannotPublishAsync(BookableInput.Capability(kind.Value), cancellationToken).ConfigureAwait(false));

        // Stores that cannot publish are left out inside the query: full pages and an exact total.
        var page = await queries.BrowseAsync(filter, new PageRequest(query.Page, query.PageSize), cancellationToken).ConfigureAwait(false);
        var urls = files.ReadUrls(page.Items.Where(i => i.ImageKey is not null).Select(i => i.ImageKey!).ToList());
        return page.Map(i => new PublicBookableItem(
            i.Id,
            i.StoreId,
            i.CategoryId,
            BookableInput.ToIso(i.Content.Name)!,
            i.Price,
            i.Currency,
            i.PriceUnit.ToString(),
            i.DurationMinutes,
            i.DeliveryMode.ToString(),
            i.AreaCode,
            i.ImageKey is null ? null : urls.GetValueOrDefault(i.ImageKey)));
    }
}

internal sealed class GetPublicBookableHandler(IBookableRepository bookables, IStoreDirectory stores, IStoredObjects files)
    : IQueryHandler<GetPublicBookableQuery, PublicBookableResponse>
{
    public async Task<Result<PublicBookableResponse>> HandleAsync(GetPublicBookableQuery query, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);

        var kind = BookableInput.Kind(query.Kind);
        if (kind.IsFailure)
        {
            return kind.Error;
        }

        var bookable = await PublicBookables.VisibleAsync(bookables, stores, query.BookableId, cancellationToken).ConfigureAwait(false);
        if (bookable is null || bookable.Value.Bookable.Kind != kind.Value)
        {
            return BookableErrors.NotFound;
        }

        var (item, store) = bookable.Value;
        var media = item.Media
            .Where(m => store.Allows360Media || m.Kind != MediaKind.Panorama360)
            .OrderBy(m => m.SortOrder)
            .ToList();
        var urls = files.ReadUrls(media.Select(m => m.FileKey).ToList());
        return new PublicBookableResponse(
            item.Id.Value,
            item.StoreId,
            BookableInput.Name(item.Kind),
            item.CategoryId.Value,
            BookableInput.ToIso(item.Content.Name)!,
            BookableInput.ToIso(item.Content.Description),
            item.Content.Highlights.Select(h => BookableInput.ToIso(h)!).ToList(),
            item.Price.Amount,
            item.Price.Currency.Code,
            item.PriceUnit.ToString(),
            item.DurationMinutes,
            item.DeliveryMode.ToString(),
            item.Location is { } location ? new LocationResponse(location.Latitude, location.Longitude, location.AreaCode) : null,
            BookableInput.DetailsJsonElement(item.Details),
            media.Select(m => new PublicMediaView(BookableInput.Media(m.Kind), m.SortOrder, urls.GetValueOrDefault(m.FileKey))).ToList());
    }
}

internal static class PublicBookables
{
    /// <summary>Approved, not archived, and its store is Active with the capability of the kind; null otherwise.</summary>
    public static async Task<(Bookable Bookable, StoreInfo Store)?> VisibleAsync(IBookableRepository bookables, IStoreDirectory stores, Guid bookableId, CancellationToken cancellationToken)
    {
        var bookable = await bookables.GetByIdAsync(new BookableId(bookableId), cancellationToken).ConfigureAwait(false);
        if (bookable is not { IsVisible: true })
        {
            return null;
        }

        var store = await stores.GetAsync(bookable.StoreId, cancellationToken).ConfigureAwait(false);
        return store is not null && store.CanPublish(BookableInput.Capability(bookable.Kind)) ? (bookable, store) : null;
    }
}

internal static class CategoryTree
{
    /// <summary>The category and every category below it.</summary>
    public static IReadOnlyCollection<BookableCategoryId> WithDescendants(IReadOnlyList<BookableCategory> all, BookableCategoryId root)
    {
        var result = new HashSet<BookableCategoryId> { root };
        var added = true;
        while (added)
        {
            added = false;
            foreach (var category in all.Where(c => c.ParentId is { } parent && result.Contains(parent) && !result.Contains(c.Id)))
            {
                result.Add(category.Id);
                added = true;
            }
        }

        return result;
    }
}

/// <summary><see cref="IBookableDirectory"/> for other modules (Reviews).</summary>
public sealed class BookableDirectory(IBookableRepository bookables) : IBookableDirectory
{
    public async Task<BookableInfo?> GetAsync(Guid bookableId, CancellationToken cancellationToken = default)
    {
        var bookable = await bookables.GetByIdAsync(new BookableId(bookableId), cancellationToken).ConfigureAwait(false);
        return bookable is null ? null : new BookableInfo(bookable.Id.Value, bookable.StoreId, BookableInput.Name(bookable.Kind), bookable.IsVisible);
    }
}
