using Microsoft.EntityFrameworkCore;
using SouqSharm.SharedKernel.Domain;
using SouqSharm.SharedKernel.Infrastructure.Persistence;
using SouqSharm.SharedKernel.Paging;
using SouqSharm.Stores.Application.Abstractions;
using SouqSharm.Stores.Contracts;
using SouqSharm.Stores.Domain.Categories;
using SouqSharm.Stores.Domain.Stores;
using SouqSharm.Stores.Infrastructure.Persistence;

namespace SouqSharm.Stores.Infrastructure.Repositories;

internal sealed class StoreRepository(StoresDbContext context)
    : EfRepository<StoresDbContext, Store, StoreId>(context), IStoreRepository
{
    protected override IQueryable<Store> QueryForLoad => Set
        .Include(s => s.Members)
        .Include(s => s.ProfileRevisions)
        .Include(s => s.StatusHistory)
        .Include(s => s.Media)
        .AsSplitQuery();

    public Task<Store?> GetByOwnerAsync(Guid userId, CancellationToken cancellationToken = default) =>
        QueryForLoad.FirstOrDefaultAsync(s => s.Members.Any(m => m.UserId == userId && m.Role == StoreRole.Owner), cancellationToken);

    public Task<bool> IsOwnerAsync(Guid userId, CancellationToken cancellationToken = default) =>
        Set.AnyAsync(s => s.Members.Any(m => m.UserId == userId), cancellationToken);

    public async Task<IReadOnlyList<Store>> ListByIdsAsync(IReadOnlyCollection<StoreId> ids, CancellationToken cancellationToken = default) =>
        await QueryForLoad.Where(s => ids.Contains(s.Id)).ToListAsync(cancellationToken).ConfigureAwait(false);
}

internal sealed class StoreCategoryRepository(StoresDbContext context)
    : EfRepository<StoresDbContext, StoreCategory, StoreCategoryId>(context), IStoreCategoryRepository
{
    public async Task<IReadOnlyList<StoreCategory>> ListAsync(CancellationToken cancellationToken = default) =>
        await Set.AsNoTracking().ToListAsync(cancellationToken).ConfigureAwait(false);
}

/// <summary><see cref="IStoreSellingIndex"/>: one query over the store status and capabilities.</summary>
internal sealed class StoreSellingIndex(StoresDbContext context) : IStoreSellingIndex
{
    public Task<IReadOnlyCollection<Guid>> ListStoresThatCannotSellAsync(CancellationToken cancellationToken = default) =>
        ListStoresThatCannotPublishAsync(PublishCapabilities.Products, cancellationToken);

    public async Task<IReadOnlyCollection<Guid>> ListStoresThatCannotPublishAsync(PublishCapabilities capability, CancellationToken cancellationToken = default)
    {
        var flag = (int)capability;
        var ids = await context.Stores.AsNoTracking()
            .Where(s => s.Status != StoreStatus.Active || ((int)s.Capabilities & flag) != flag)
            .Select(s => s.Id)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
        return ids.Select(id => id.Value).ToList();
    }
}

/// <summary>Team and public store lists, and the review queue (projections, no tracking).</summary>
internal sealed class StoreQueries(StoresDbContext context) : IStoreQueries
{
    public Task<PagedList<StoreRow>> ListAsync(StoreStatus? status, StoreCategoryId? categoryId, StoreNumber? number, string? search, PageRequest page, CancellationToken cancellationToken = default)
    {
        var stores = Filter(context.Stores.AsNoTracking(), categoryId, search);
        if (status is { } wanted)
        {
            stores = stores.Where(s => s.Status == wanted);
        }

        if (number is not null)
        {
            stores = stores.Where(s => s.Number == number);
        }

        return PageAsync(stores.StableOrder(s => s.CreatedAtUtc, s => s.Id), page, cancellationToken);
    }

    public Task<PagedList<StoreRow>> ListActiveAsync(StoreCategoryId? categoryId, string? search, PageRequest page, CancellationToken cancellationToken = default)
    {
        var stores = Filter(context.Stores.AsNoTracking(), categoryId, search)
            .Where(s => s.Status == StoreStatus.Active && s.Profile != null);
        return PageAsync(stores.StableOrder(s => s.Number, s => s.Id, descending: false), page, cancellationToken);
    }

    public async Task<IReadOnlyList<OwnerLink>> OwnerLinksAsync(CancellationToken cancellationToken = default)
    {
        var links = await context.Stores.AsNoTracking()
            .SelectMany(s => s.Members
                .Where(m => m.Role == StoreRole.Owner)
                .Select(m => new { m.UserId, StoreId = s.Id, s.Number, s.Status }))
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
        return links.Select(l => new OwnerLink(l.UserId, l.StoreId.Value, l.Number.Value, l.Status)).ToList();
    }

    public async Task<IReadOnlyList<StoreReviewItem>> ReviewQueueAsync(int take, CancellationToken cancellationToken = default)
    {
        var edits = await context.Stores.AsNoTracking()
            .Where(s => s.Status != StoreStatus.Closed)
            .SelectMany(s => s.ProfileRevisions
                .Where(r => r.Approval.State == ApprovalState.Pending)
                .Select(r => new { StoreId = s.Id, s.Number, ItemId = r.Id, r.Approval.SubmittedAtUtc }))
            .OrderBy(x => x.SubmittedAtUtc)
            .Take(take)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        var media = await context.Stores.AsNoTracking()
            .Where(s => s.Status != StoreStatus.Closed)
            .SelectMany(s => s.Media
                .Where(m => m.Approval.State == ApprovalState.Pending)
                .Select(m => new { StoreId = s.Id, s.Number, ItemId = m.Id, m.Approval.SubmittedAtUtc }))
            .OrderBy(x => x.SubmittedAtUtc)
            .Take(take)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        return edits.Select(e => new StoreReviewItem(e.StoreId.Value, e.Number.Value, "profile", e.ItemId, e.SubmittedAtUtc))
            .Concat(media.Select(m => new StoreReviewItem(m.StoreId.Value, m.Number.Value, "media", m.ItemId, m.SubmittedAtUtc)))
            .OrderBy(i => i.SubmittedAtUtc)
            .Take(take)
            .ToList();
    }

    private static IQueryable<Store> Filter(IQueryable<Store> stores, StoreCategoryId? categoryId, string? search)
    {
        if (categoryId is { } category)
        {
            stores = stores.Where(s => s.CategoryId == category);
        }

        if (!string.IsNullOrEmpty(search))
        {
            var pattern = SearchText.ContainsPattern(search);
            stores = stores.Where(s => EF.Functions.Like(s.SearchText, pattern));
        }

        return stores;
    }

    private static async Task<PagedList<StoreRow>> PageAsync(IQueryable<Store> stores, PageRequest page, CancellationToken cancellationToken)
    {
        var rows = await stores
            .Select(s => new
            {
                s.Id,
                s.Number,
                s.CategoryId,
                s.Status,
                s.Profile,
                Owner = s.Members.Where(m => m.Role == StoreRole.Owner).Select(m => (Guid?)m.UserId).FirstOrDefault(),
                HasPendingEdit = s.ProfileRevisions.Any(r => r.Approval.State == ApprovalState.Pending),
                PendingMedia = s.Media.Count(m => m.Approval.State == ApprovalState.Pending),
                Logo = s.Media
                    .Where(m => m.Role == StoreMediaRole.Logo && m.Approval.State == ApprovalState.Approved)
                    .Select(m => m.Item.FileKey)
                    .FirstOrDefault(),
                s.CreatedAtUtc,
            })
            .ToPagedListAsync(page, cancellationToken)
            .ConfigureAwait(false);

        return rows.Map(r => new StoreRow(
            r.Id.Value, r.Number.Value, r.CategoryId.Value, r.Status, r.Profile, r.Owner, r.HasPendingEdit, r.PendingMedia, r.Logo, r.CreatedAtUtc));
    }
}

internal sealed class StoreNumberSequence(StoresDbContext context) : IStoreNumberSequence
{
    public Task<long> NextAsync(CancellationToken cancellationToken = default) =>
        DbSequence.NextAsync(context, StoresDbContext.SchemaName, StoresDbContext.StoreNumberSequence, cancellationToken);
}
