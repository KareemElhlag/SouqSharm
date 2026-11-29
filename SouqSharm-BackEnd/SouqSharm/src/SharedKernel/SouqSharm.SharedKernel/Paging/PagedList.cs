namespace SouqSharm.SharedKernel.Paging;

/// <summary>One page of items plus the numbers a client needs to render paging.</summary>
public sealed class PagedList<T>
{
    public PagedList(IReadOnlyList<T> items, PageRequest request, int totalCount)
    {
        ArgumentNullException.ThrowIfNull(items);
        ArgumentNullException.ThrowIfNull(request);
        ArgumentOutOfRangeException.ThrowIfNegative(totalCount);

        Items = items;
        Page = request.Page;
        PageSize = request.PageSize;
        TotalCount = totalCount;
    }

    public IReadOnlyList<T> Items { get; }

    public int Page { get; }

    public int PageSize { get; }

    public int TotalCount { get; }

    public int TotalPages => TotalCount == 0 ? 0 : (int)Math.Ceiling(TotalCount / (double)PageSize);

    public bool HasPrevious => Page > 1;

    public bool HasNext => Page < TotalPages;

    /// <summary>Projects items (e.g. entity → response DTO) keeping the paging numbers.</summary>
    public PagedList<TOut> Map<TOut>(Func<T, TOut> selector)
    {
        ArgumentNullException.ThrowIfNull(selector);
        return new PagedList<TOut>(Items.Select(selector).ToArray(), new PageRequest(Page, PageSize), TotalCount);
    }
}
