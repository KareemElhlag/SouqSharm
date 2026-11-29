using SouqSharm.SharedKernel.Errors;
using SouqSharm.SharedKernel.Paging;

namespace SouqSharm.SharedKernel.UnitTests;

public sealed class PagingTests
{
    private sealed record Item(string Name, int Price);

    private static readonly Item[] Items =
    [
        new("b", 30), new("a", 10), new("c", 20), new("a", 5),
    ];

    private static readonly SortMap<Item> Sort = new SortMap<Item>()
        .Add("name", i => i.Name)
        .Add("price", i => i.Price)
        .WithDefault("name");

    [Theory]
    [InlineData(0, 0, 1, 1)]
    [InlineData(-5, 20, 1, 20)]
    [InlineData(3, 1000, 3, PageRequest.MaxPageSize)]
    public void PageRequest_NormalizesOutOfRangeValues(int page, int size, int expectedPage, int expectedSize)
    {
        var request = new PageRequest(page, size);

        Assert.Equal(expectedPage, request.Page);
        Assert.Equal(expectedSize, request.PageSize);
    }

    [Fact]
    public void PagedList_CalculatesPages()
    {
        var list = new PagedList<int>([1, 2], new PageRequest(2, 2), totalCount: 5);

        Assert.Equal(3, list.TotalPages);
        Assert.True(list.HasPrevious);
        Assert.True(list.HasNext);
        Assert.Equal(new[] { "1", "2" }, list.Map(i => i.ToString(System.Globalization.CultureInfo.InvariantCulture)).Items);
    }

    [Fact]
    public void SortMap_AppliesMultipleFields_WithDescending()
    {
        var sorted = Sort.Apply(Items.AsQueryable(), "name,-price").Value.ToArray();

        Assert.Equal(new[] { 10, 5, 30, 20 }, sorted.Select(i => i.Price));
    }

    [Fact]
    public void SortMap_UsesDefault_WhenClientSendsNone()
    {
        var sorted = Sort.Apply(Items.AsQueryable(), null).Value.ToArray();

        Assert.Equal("a", sorted[0].Name);
        Assert.Equal("c", sorted[^1].Name);
    }

    [Fact]
    public void SortMap_RejectsUnknownField()
    {
        var result = Sort.Apply(Items.AsQueryable(), "price,password");

        Assert.Equal(SharedKernelErrorCodes.Sort.UnknownField, result.Error.Code);
        Assert.Equal("password", result.Error.Parameters["field"]);
    }
}
