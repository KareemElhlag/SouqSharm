using SouqSharm.SharedKernel.Abstractions;
using SouqSharm.SharedKernel.Paging;
using SouqSharm.Stores.Domain.Categories;
using SouqSharm.Stores.Domain.Stores;

namespace SouqSharm.Stores.Application.Abstractions;

/// <summary>The Stores module's unit of work (schema stores).</summary>
public interface IStoresUnitOfWork : IUnitOfWork;

/// <summary>
/// Logs a cross-module step that was undone because the store transaction did not commit, and an undo that failed.
/// A failed undo is never thrown: the original error stays the answer, and the state it leaves is safe to retry.
/// </summary>
public interface IStoresCompensationLog
{
    /// <param name="operation">"suspend-with-owner" or "restore-with-owner".</param>
    /// <param name="cause">Why the store transaction did not commit (an error code or an exception type).</param>
    void Undone(string operation, Guid storeId, Guid ownerId, string cause);

    /// <param name="failure">The undo's error code or exception message.</param>
    /// <param name="exception">The undo's exception, when it threw.</param>
    void UndoFailed(string operation, Guid storeId, Guid ownerId, string cause, string failure, Exception? exception);
}

public interface IStoreRepository : IRepository<Store, StoreId>
{
    /// <summary>The store whose owner is <paramref name="userId"/>, with its members, revisions and status log.</summary>
    Task<Store?> GetByOwnerAsync(Guid userId, CancellationToken cancellationToken = default);

    /// <summary>True when the account already owns a store (one merchant, one store; the unique index backs it).</summary>
    Task<bool> IsOwnerAsync(Guid userId, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<Store>> ListByIdsAsync(IReadOnlyCollection<StoreId> ids, CancellationToken cancellationToken = default);
}

public interface IStoreCategoryRepository : IRepository<StoreCategory, StoreCategoryId>
{
    Task<IReadOnlyList<StoreCategory>> ListAsync(CancellationToken cancellationToken = default);
}

/// <summary>Read-only lists for the team and the public (projections, no aggregates).</summary>
public interface IStoreQueries
{
    /// <summary>
    /// Team list: any status, filtered by status, category, an exact store number and a search over the number and the
    /// names; newest first with the id as tie-breaker (stable pages).
    /// </summary>
    Task<PagedList<StoreRow>> ListAsync(StoreStatus? status, StoreCategoryId? categoryId, StoreNumber? number, string? search, PageRequest page, CancellationToken cancellationToken = default);

    /// <summary>Public list: active stores only, with their approved logo.</summary>
    Task<PagedList<StoreRow>> ListActiveAsync(StoreCategoryId? categoryId, string? search, PageRequest page, CancellationToken cancellationToken = default);

    /// <summary>Waiting profile edits and photos, oldest first (at most <paramref name="take"/>).</summary>
    Task<IReadOnlyList<StoreReviewItem>> ReviewQueueAsync(int take, CancellationToken cancellationToken = default);

    /// <summary>Every merchant linked to a store as its owner (one row per store with an owner).</summary>
    Task<IReadOnlyList<OwnerLink>> OwnerLinksAsync(CancellationToken cancellationToken = default);
}

public sealed record StoreRow(
    Guid Id,
    string Number,
    Guid CategoryId,
    StoreStatus Status,
    StoreProfile? Profile,
    Guid? OwnerUserId,
    bool HasPendingEdit,
    int PendingMedia,
    string? LogoKey,
    DateTimeOffset CreatedAtUtc);

public sealed record OwnerLink(Guid UserId, Guid StoreId, string StoreNumber, StoreStatus Status);

/// <param name="Kind">"profile" or "media".</param>
/// <param name="ItemId">The revision id or the media id to approve or reject.</param>
public sealed record StoreReviewItem(Guid StoreId, string StoreNumber, string Kind, Guid ItemId, DateTimeOffset SubmittedAtUtc);

/// <summary>Next store number from a database sequence (never MAX + 1).</summary>
public interface IStoreNumberSequence
{
    Task<long> NextAsync(CancellationToken cancellationToken = default);
}
