using Microsoft.EntityFrameworkCore;
using SouqSharm.Bookables.Application.Abstractions;
using SouqSharm.Bookables.Domain.Bookings;
using SouqSharm.Bookables.Domain.Catalog;
using SouqSharm.Bookables.Domain.Categories;
using SouqSharm.Bookables.Infrastructure.Persistence;
using SouqSharm.SharedKernel.Domain;
using SouqSharm.SharedKernel.Infrastructure.Persistence;
using SouqSharm.SharedKernel.Paging;

namespace SouqSharm.Bookables.Infrastructure.Repositories;

internal sealed class BookableRepository(BookablesDbContext context)
    : EfRepository<BookablesDbContext, Bookable, BookableId>(context), IBookableRepository;

internal sealed class BookableCategoryRepository(BookablesDbContext context)
    : EfRepository<BookablesDbContext, BookableCategory, BookableCategoryId>(context), IBookableCategoryRepository
{
    public async Task<IReadOnlyList<BookableCategory>> ListAsync(BookableKind? kind, CancellationToken cancellationToken = default) =>
        await Set.AsNoTracking().Where(c => kind == null || c.Kind == kind).ToListAsync(cancellationToken).ConfigureAwait(false);
}

internal sealed class BookingRequestRepository(BookablesDbContext context)
    : EfRepository<BookablesDbContext, BookingRequest, BookingRequestId>(context), IBookingRequestRepository
{
    public Task<BookingRequest?> FindByIdempotencyKeyAsync(Guid customerId, string key, CancellationToken cancellationToken = default) =>
        Set.FirstOrDefaultAsync(b => b.CustomerId == customerId && b.IdempotencyKey == key, cancellationToken);

    public async Task<IReadOnlyList<BookingRequest>> ListStaleAsync(DateTimeOffset createdBefore, int max, CancellationToken cancellationToken = default) =>
        await Set.Where(b => b.Status == BookingStatus.Requested && b.CreatedAtUtc <= createdBefore)
            .OrderBy(b => b.CreatedAtUtc)
            .Take(max)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

    public async Task<IReadOnlyList<BookingRequest>> ListForHoldAsync(Guid? customerId, Guid? storeId, bool onHold, CancellationToken cancellationToken = default)
    {
        var query = Of(Set, customerId, storeId);
        query = onHold
            ? query.Where(b => b.Status == BookingStatus.OnHold)
            : query.Where(b => b.Status == BookingStatus.Requested || b.Status == BookingStatus.Contacted || b.Status == BookingStatus.Confirmed);
        return await query.OrderBy(b => b.CreatedAtUtc).ToListAsync(cancellationToken).ConfigureAwait(false);
    }

    public Task<int> CountOpenAsync(Guid? customerId, Guid? storeId, CancellationToken cancellationToken = default) =>
        Of(Set.AsNoTracking(), customerId, storeId)
            .CountAsync(b => b.Status != BookingStatus.Completed && b.Status != BookingStatus.Cancelled, cancellationToken);

    private static IQueryable<BookingRequest> Of(IQueryable<BookingRequest> query, Guid? customerId, Guid? storeId)
    {
        if (customerId is { } customer)
        {
            query = query.Where(b => b.CustomerId == customer);
        }

        if (storeId is { } store)
        {
            query = query.Where(b => b.StoreId == store);
        }

        return query;
    }
}

internal sealed class BookingNumberSequence(BookablesDbContext context) : IBookingNumberSequence
{
    public Task<long> NextAsync(CancellationToken cancellationToken = default) =>
        DbSequence.NextAsync(context, BookablesDbContext.SchemaName, BookablesDbContext.BookingNumberSequence, cancellationToken);
}

/// <summary>Lists straight from the tables (no tracking).</summary>
internal sealed class BookableQueries(BookablesDbContext context) : IBookableQueries
{
    public Task<PagedList<BookableListItem>> ListPendingAsync(BookableKind? kind, PageRequest page, CancellationToken cancellationToken = default)
    {
        var query = context.Bookables.Where(b => !b.IsArchived && b.Approval.State == ApprovalState.Pending);
        if (kind is { } wanted)
        {
            query = query.Where(b => b.Kind == wanted);
        }

        return PageAsync(query.OrderBy(b => b.Approval.SubmittedAtUtc), page, cancellationToken);
    }

    public Task<PagedList<BookableListItem>> ListAllAsync(BookableKind? kind, string? state, Guid? storeId, string? search, PageRequest page, CancellationToken cancellationToken = default)
    {
        var query = context.Bookables.AsQueryable();
        if (kind is { } wanted)
        {
            query = query.Where(b => b.Kind == wanted);
        }

        if (string.Equals(state, "Archived", StringComparison.OrdinalIgnoreCase))
        {
            query = query.Where(b => b.IsArchived);
        }
        else if (Enum.TryParse<ApprovalState>(state, ignoreCase: true, out var approval))
        {
            query = query.Where(b => !b.IsArchived && b.Approval.State == approval);
        }

        if (storeId is { } store)
        {
            query = query.Where(b => b.StoreId == store);
        }

        if (!string.IsNullOrEmpty(search))
        {
            var pattern = SearchText.ContainsPattern(search);
            query = query.Where(b => EF.Functions.Like(b.SearchText, pattern));
        }

        return PageAsync(query.StableOrder(b => b.CreatedAtUtc, b => b.Id), page, cancellationToken);
    }

    public Task<PagedList<BookableListItem>> ListForStoreAsync(Guid storeId, BookableKind kind, string? state, PageRequest page, CancellationToken cancellationToken = default)
    {
        var query = context.Bookables.Where(b => b.StoreId == storeId && b.Kind == kind);
        if (string.Equals(state, "Archived", StringComparison.OrdinalIgnoreCase))
        {
            query = query.Where(b => b.IsArchived);
        }
        else if (Enum.TryParse<ApprovalState>(state, ignoreCase: true, out var approval))
        {
            query = query.Where(b => !b.IsArchived && b.Approval.State == approval);
        }

        return PageAsync(query.OrderByDescending(b => b.CreatedAtUtc), page, cancellationToken);
    }

    public async Task<PagedList<BookableCatalogRow>> BrowseAsync(BookableFilter filter, PageRequest page, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(filter);
        var query = context.Bookables.AsNoTracking()
            .Where(b => b.Kind == filter.Kind && !b.IsArchived && b.Approval.State == ApprovalState.Approved);

        if (filter.CategoryIds.Count > 0)
        {
            var ids = filter.CategoryIds.ToList();
            query = query.Where(b => ids.Contains(b.CategoryId));
        }

        if (filter.StoreId is { } storeId)
        {
            query = query.Where(b => b.StoreId == storeId);
        }

        if (filter.ExcludedStoreIds is { Count: > 0 } excluded)
        {
            var blocked = excluded.ToList();
            query = query.Where(b => !blocked.Contains(b.StoreId));
        }

        if (!string.IsNullOrEmpty(filter.Search))
        {
            var pattern = "%" + filter.Search.Replace("\\", "\\\\", StringComparison.Ordinal).Replace("%", "\\%", StringComparison.Ordinal).Replace("_", "\\_", StringComparison.Ordinal) + "%";
            query = query.Where(b => EF.Functions.Like(b.SearchText, pattern));
        }

        if (filter.MinPrice is { } min)
        {
            query = query.Where(b => b.Price.Amount >= min);
        }

        if (filter.MaxPrice is { } max)
        {
            query = query.Where(b => b.Price.Amount <= max);
        }

        if (filter.MaxDurationMinutes is { } duration)
        {
            query = query.Where(b => b.DurationMinutes != null && b.DurationMinutes <= duration);
        }

        if (filter.DeliveryMode is { } mode)
        {
            query = query.Where(b => b.DeliveryMode == mode);
        }

        if (filter.AreaCode is { } area)
        {
            query = query.Where(b => b.AreaCode == area);
        }

        if (filter.StartsFrom is { } from)
        {
            query = query.Where(b => b.LastIntakeOn != null && b.LastIntakeOn >= from);
        }

        query = filter.Sort switch
        {
            "price" => query.OrderBy(b => b.Price.Amount).ThenBy(b => b.Id),
            "-price" => query.OrderByDescending(b => b.Price.Amount).ThenBy(b => b.Id),
            _ => query.OrderByDescending(b => b.Approval.SubmittedAtUtc).ThenBy(b => b.Id),
        };

        var rows = await query
            .Select(b => new
            {
                b.Id,
                b.StoreId,
                b.CategoryId,
                b.Content,
                b.Price.Amount,
                b.Price.Currency,
                b.PriceUnit,
                b.DurationMinutes,
                b.DeliveryMode,
                b.AreaCode,
                Media = EF.Property<List<MediaItem>>(b, "_media"),
            })
            .ToPagedListAsync(page, cancellationToken)
            .ConfigureAwait(false);

        return rows.Map(r => new BookableCatalogRow(
            r.Id.Value,
            r.StoreId,
            r.CategoryId.Value,
            r.Content,
            r.Amount,
            r.Currency.Code,
            r.PriceUnit,
            r.DurationMinutes,
            r.DeliveryMode,
            r.AreaCode,
            r.Media.Where(m => m.Kind == MediaKind.Image).OrderBy(m => m.SortOrder).Select(m => m.FileKey).FirstOrDefault()));
    }

    private static async Task<PagedList<BookableListItem>> PageAsync(IQueryable<Bookable> query, PageRequest page, CancellationToken cancellationToken)
    {
        var rows = await query.AsNoTracking()
            .Select(b => new
            {
                b.Id,
                b.StoreId,
                b.Kind,
                b.Content,
                b.Price.Amount,
                b.Price.Currency,
                b.PriceUnit,
                b.Approval.State,
                b.IsArchived,
                b.Approval.SubmittedAtUtc,
                b.Version,
            })
            .ToPagedListAsync(page, cancellationToken)
            .ConfigureAwait(false);

        return rows.Map(r => new BookableListItem(
            r.Id.Value,
            r.StoreId,
            r.Kind.ToString().ToLowerInvariant(),
            r.Content.Name.Get(r.Content.SourceLanguage),
            r.Amount,
            r.Currency.Code,
            r.PriceUnit.ToString(),
            r.State.ToString(),
            r.IsArchived,
            r.SubmittedAtUtc,
            r.Version));
    }
}

internal sealed class BookingQueries(BookablesDbContext context) : IBookingQueries
{
    public Task<PagedList<BookingListItem>> ListForCustomerAsync(Guid customerId, PageRequest page, CancellationToken cancellationToken = default) =>
        Page(context.Bookings.Where(b => b.CustomerId == customerId), page, cancellationToken);

    public Task<PagedList<BookingListItem>> ListForStoreAsync(Guid storeId, string? status, PageRequest page, CancellationToken cancellationToken = default) =>
        Page(ByStatus(context.Bookings.Where(b => b.StoreId == storeId), status), page, cancellationToken);

    public Task<PagedList<BookingListItem>> ListAsync(BookingFilter filter, PageRequest page, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(filter);
        var query = ByStatus(context.Bookings.AsQueryable(), filter.Status);
        if (filter.StoreId is { } storeId)
        {
            query = query.Where(b => b.StoreId == storeId);
        }

        if (BookableRules.Parse(filter.Kind) is { } kind)
        {
            query = query.Where(b => b.Kind == kind);
        }

        if (!string.IsNullOrWhiteSpace(filter.Number))
        {
            var number = filter.Number.Trim().ToUpperInvariant();
            query = query.Where(b => b.Number == number);
        }

        return Page(query, page, cancellationToken);
    }

    private static IQueryable<BookingRequest> ByStatus(IQueryable<BookingRequest> query, string? status) =>
        Enum.TryParse<BookingStatus>(status, ignoreCase: true, out var parsed) ? query.Where(b => b.Status == parsed) : query;

    private static async Task<PagedList<BookingListItem>> Page(IQueryable<BookingRequest> query, PageRequest page, CancellationToken cancellationToken)
    {
        var rows = await query.AsNoTracking()
            .OrderByDescending(b => b.CreatedAtUtc)
            .Select(b => new
            {
                b.Id,
                b.Number,
                b.StoreId,
                b.StoreNumber,
                b.BookableId,
                b.Kind,
                b.BookableName,
                b.CustomerId,
                b.CustomerName,
                b.Status,
                b.Date,
                b.People,
                b.Total.Amount,
                b.Total.Currency,
                b.CreatedAtUtc,
            })
            .ToPagedListAsync(page, cancellationToken)
            .ConfigureAwait(false);

        return rows.Map(r => new BookingListItem(
            r.Id.Value,
            r.Number,
            r.StoreId,
            r.StoreNumber,
            r.BookableId.Value,
            r.Kind.ToString().ToLowerInvariant(),
            r.BookableName.Get(LanguageOf(r.BookableName)),
            r.CustomerId,
            r.CustomerName,
            r.Status.ToString(),
            r.Date,
            r.People,
            r.Amount,
            r.Currency.Code,
            r.CreatedAtUtc));
    }

    private static SouqSharm.SharedKernel.Primitives.LanguageCode LanguageOf(SouqSharm.SharedKernel.Primitives.LocalizedText text) => text.Values.Keys.First();
}
