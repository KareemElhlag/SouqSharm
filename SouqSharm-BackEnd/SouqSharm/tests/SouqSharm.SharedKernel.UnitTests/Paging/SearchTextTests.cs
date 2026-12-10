using SouqSharm.SharedKernel.Domain;
using SouqSharm.SharedKernel.Errors;
using SouqSharm.SharedKernel.Paging;

namespace SouqSharm.SharedKernel.UnitTests;

public sealed class SearchTextTests
{
    [Theory]
    [InlineData(null, null)]
    [InlineData("   ", null)]
    [InlineData("  sea bakery ", "sea bakery")]
    public void Normalize_TrimsAndTreatsBlankAsNoFilter(string? input, string? expected) =>
        Assert.Equal(expected, SearchText.Normalize(input));

    [Fact]
    public void Normalize_CutsAtTheMaximumLength() =>
        Assert.Equal(SearchText.MaxLength, SearchText.Normalize(new string('x', 500))!.Length);

    [Fact]
    public void ContainsPattern_MatchesWildcardsLiterally() =>
        Assert.Equal(@"%50\% off\_now\\%", SearchText.ContainsPattern(@"50% off_now\"));

    [Fact]
    public void ParseEnum_AcceptsAnyCase_AndRejectsUnknownValues()
    {
        Assert.Equal(ApprovalState.Pending, ListFilters.ParseEnum<ApprovalState>("pending", "state").Value);
        Assert.Null(ListFilters.ParseEnum<ApprovalState>(" ", "state").Value);

        var error = ListFilters.ParseEnum<ApprovalState>("Lost", "state").Error;
        Assert.Equal(SharedKernelErrorCodes.Validation.Invalid, error.Code);
        Assert.Equal("state", error.Field);
    }

    [Fact]
    public void PageRequest_IsBounded()
    {
        var page = new PageRequest(0, 1000);
        Assert.Equal((1, PageRequest.MaxPageSize), (page.Page, page.PageSize));
    }
}
