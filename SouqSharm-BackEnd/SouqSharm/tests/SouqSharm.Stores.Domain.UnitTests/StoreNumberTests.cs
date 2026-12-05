using SouqSharm.Stores.Domain.Errors;
using SouqSharm.Stores.Domain.Stores;

namespace SouqSharm.Stores.Domain.UnitTests;

public sealed class StoreNumberTests
{
    [Fact]
    public void From_Sequence_FormatsTheNumber() => Assert.Equal("SS-100001", StoreNumber.From(100_001).Value.Value);

    [Fact]
    public void From_TooSmall_Fails() => Assert.Equal(StoresErrorCodes.StoreNumber.Invalid, StoreNumber.From(99_999).Error.Code);

    [Theory]
    [InlineData("ss-123456", "SS-123456")]
    [InlineData(" SS-1234567 ", "SS-1234567")]
    public void Create_Normalises(string input, string expected) => Assert.Equal(expected, StoreNumber.Create(input).Value.Value);

    [Theory]
    [InlineData(null)]
    [InlineData("SS-12345")]
    [InlineData("XX-123456")]
    [InlineData("SS-12A456")]
    public void Create_RejectsBadValues(string? input) => Assert.True(StoreNumber.Create(input).IsFailure);
}
