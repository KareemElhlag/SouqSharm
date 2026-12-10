using SouqSharm.SharedKernel.Messaging;
using SouqSharm.SharedKernel.Paging;
using SouqSharm.SharedKernel.Primitives;
using SouqSharm.SharedKernel.Results;
using SouqSharm.SharedServices.Contracts.Storage;
using SouqSharm.Stores.Application.Abstractions;
using SouqSharm.Stores.Domain.Categories;
using SouqSharm.Stores.Domain.Errors;
using SouqSharm.Stores.Domain.Stores;

namespace SouqSharm.Stores.Application.Stores;

/// <summary>GET api/admin/stores?status&amp;categoryId&amp;number&amp;search&amp;page&amp;pageSize. <c>number</c> is exact (SS-…): the lookup used to link a merchant to a store.</summary>
public sealed record ListStoresQuery(string? Status, Guid? CategoryId, string? Search, int Page = 1, int PageSize = 20, string? Number = null) : IQuery<PagedList<StoreListItem>>;

/// <summary>GET api/admin/stores/review-queue: waiting profile edits and photos, oldest first.</summary>
public sealed record StoreReviewQueueQuery(int Take = 100) : IQuery<IReadOnlyList<StoreReviewItem>>;

/// <summary>GET api/stores?categoryId&amp;search&amp;page: active stores only.</summary>
public sealed record ListPublicStoresQuery(Guid? CategoryId, string? Search, int Page = 1, int PageSize = 20) : IQuery<PagedList<PublicStoreListItem>>;

/// <summary>GET api/stores/{id}: an active store as customers see it.</summary>
public sealed record GetPublicStoreQuery(Guid StoreId) : IQuery<PublicStoreResponse>;

public sealed record StoreListItem(
    Guid Id,
    string Number,
    Guid CategoryId,
    string Status,
    IReadOnlyDictionary<string, string>? Name,
    Guid? OwnerUserId,
    bool HasPendingEdit,
    int PendingMedia,
    DateTimeOffset CreatedAtUtc);

public sealed record PublicStoreListItem(Guid Id, string Number, Guid CategoryId, IReadOnlyDictionary<string, string>? Name, string? LogoUrl);

public sealed record PublicStoreMedia(Guid Id, string Role, string Kind, int SortOrder, string? Url);

public sealed record PublicStoreLocation(double Latitude, double Longitude, string? Address);

public sealed record PublicStoreContact(string? Phone, string? Address);

public sealed record PublicStoreResponse(
    Guid Id,
    string Number,
    Guid CategoryId,
    string Currency,
    IReadOnlyDictionary<string, string>? Name,
    IReadOnlyDictionary<string, string>? Description,
    IReadOnlyList<PublicStoreMedia> Media,
    PublicStoreLocation? Location,
    PublicStoreContact? DirectContact);

internal static class StoreFilters
{
    /// <summary>The stored search text is lower case.</summary>
    public static string? Search(string? search) => SearchText.Normalize(search)?.ToLowerInvariant();
}

internal sealed class ListStoresHandler(IStoreQueries queries) : IQueryHandler<ListStoresQuery, PagedList<StoreListItem>>
{
    public async Task<Result<PagedList<StoreListItem>>> HandleAsync(ListStoresQuery query, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        StoreStatus? status = null;
        if (!string.IsNullOrWhiteSpace(query.Status))
        {
            if (!Enum.TryParse<StoreStatus>(query.Status, ignoreCase: true, out var parsed) || !Enum.IsDefined(parsed))
            {
                return StoreErrors.StatusInvalid.ForField("status");
            }

            status = parsed;
        }

        StoreNumber? number = null;
        if (!string.IsNullOrWhiteSpace(query.Number))
        {
            var parsedNumber = StoreNumber.Create(query.Number.Trim().ToUpperInvariant());
            if (parsedNumber.IsFailure)
            {
                return parsedNumber.Error.ForField("number");
            }

            number = parsedNumber.Value;
        }

        var rows = await queries.ListAsync(
            status,
            query.CategoryId is { } id ? new StoreCategoryId(id) : null,
            number,
            StoreFilters.Search(query.Search),
            new PageRequest(query.Page, query.PageSize),
            cancellationToken).ConfigureAwait(false);

        return rows.Map(r => new StoreListItem(
            r.Id, r.Number, r.CategoryId, r.Status.ToString(), StoreTexts.ToIso(r.Profile?.Name), r.OwnerUserId, r.HasPendingEdit, r.PendingMedia, r.CreatedAtUtc));
    }
}

internal sealed class StoreReviewQueueHandler(IStoreQueries queries) : IQueryHandler<StoreReviewQueueQuery, IReadOnlyList<StoreReviewItem>>
{
    public async Task<Result<IReadOnlyList<StoreReviewItem>>> HandleAsync(StoreReviewQueueQuery query, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        var items = await queries.ReviewQueueAsync(Math.Clamp(query.Take, 1, PageRequest.MaxPageSize), cancellationToken).ConfigureAwait(false);
        return Result.Success(items);
    }
}

internal sealed class ListPublicStoresHandler(IStoreQueries queries, IStoredObjects files) : IQueryHandler<ListPublicStoresQuery, PagedList<PublicStoreListItem>>
{
    public async Task<Result<PagedList<PublicStoreListItem>>> HandleAsync(ListPublicStoresQuery query, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        var rows = await queries.ListActiveAsync(
            query.CategoryId is { } id ? new StoreCategoryId(id) : null,
            StoreFilters.Search(query.Search),
            new PageRequest(query.Page, query.PageSize),
            cancellationToken).ConfigureAwait(false);

        var urls = files.ReadUrls(rows.Items.Where(r => r.LogoKey is not null).Select(r => r.LogoKey!).ToList());
        return rows.Map(r => new PublicStoreListItem(
            r.Id, r.Number, r.CategoryId, StoreTexts.ToIso(r.Profile?.Name), r.LogoKey is null ? null : urls.GetValueOrDefault(r.LogoKey)));
    }
}

internal sealed class GetPublicStoreHandler(IStoreRepository stores, IStoredObjects files) : IQueryHandler<GetPublicStoreQuery, PublicStoreResponse>
{
    public async Task<Result<PublicStoreResponse>> HandleAsync(GetPublicStoreQuery query, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        var store = await stores.GetByIdAsync(new StoreId(query.StoreId), cancellationToken).ConfigureAwait(false);
        if (store is not { IsActive: true, Profile: not null })
        {
            return StoreErrors.StoreNotFound;
        }

        var visible = store.VisibleMedia.OrderBy(m => m.Role).ThenBy(m => m.Item.SortOrder).ToList();
        var urls = files.ReadUrls(visible.Select(m => m.Item.FileKey).ToList());
        return new PublicStoreResponse(
            store.Id.Value,
            store.Number.Value,
            store.CategoryId.Value,
            store.Currency.Code,
            StoreTexts.ToIso(store.Profile.Name),
            StoreTexts.ToIso(store.Profile.Description),
            visible.Select(m => new PublicStoreMedia(
                m.Id,
                m.Role.ToString().ToLowerInvariant(),
                m.Item.Kind == SouqSharm.SharedKernel.Domain.MediaKind.Panorama360 ? "panorama360" : "image",
                m.Item.SortOrder,
                urls.GetValueOrDefault(m.Item.FileKey))).ToList(),
            // The written address is public only after staff publish it; the map pin stays visible.
            store.Location is { } l ? new PublicStoreLocation(l.Latitude, l.Longitude, store.AddressPublished ? l.Address : null) : null,
            store.DirectContact is { } c ? new PublicStoreContact(c.Phone, c.Address) : null);
    }
}
