namespace SouqSharm.SharedKernel.Paging;

/// <summary>
/// Which page to read. Out-of-range values are normalized (page ≥ 1, 1 ≤ size ≤ <see cref="MaxPageSize"/>)
/// so a client can never request an unbounded list.
/// </summary>
public sealed record PageRequest
{
    public const int DefaultPageSize = 20;
    public const int MaxPageSize = 100;
    private const int MaxPage = int.MaxValue / MaxPageSize;

    public PageRequest(int page = 1, int pageSize = DefaultPageSize)
    {
        Page = Math.Clamp(page, 1, MaxPage);
        PageSize = Math.Clamp(pageSize, 1, MaxPageSize);
    }

    public int Page { get; }

    public int PageSize { get; }

    public int Skip => (Page - 1) * PageSize;
}
