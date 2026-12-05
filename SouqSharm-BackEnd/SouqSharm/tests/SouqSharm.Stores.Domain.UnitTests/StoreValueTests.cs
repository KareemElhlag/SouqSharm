using SouqSharm.SharedKernel.Primitives;
using SouqSharm.Stores.Domain.Errors;
using SouqSharm.Stores.Domain.Stores;

namespace SouqSharm.Stores.Domain.UnitTests;

public sealed class StoreValueTests
{
    [Fact]
    public void Profile_NeedsTheSourceLanguage_InNameAndDescription()
    {
        Assert.Equal(StoresErrorCodes.Profile.SourceLanguageMissing,
            StoreProfile.Create(LanguageCode.English, TestData.Text("اسم"), null).Error.Code);
        Assert.Equal(StoresErrorCodes.Profile.SourceLanguageMissing,
            StoreProfile.Create(LanguageCode.Arabic, TestData.Text("اسم"), LocalizedText.Create(LanguageCode.English, "d").Value).Error.Code);
        Assert.True(StoreProfile.Create(LanguageCode.Arabic, TestData.Text("اسم"), null).IsSuccess);
    }

    [Fact]
    public void Profile_LimitsNameAndDescriptionLength()
    {
        var longName = TestData.Text(new string('ن', StoreProfile.MaxNameLength + 1));
        var longText = TestData.Text(new string('و', StoreProfile.MaxDescriptionLength + 1));

        Assert.Equal(StoresErrorCodes.Profile.NameInvalid, StoreProfile.Create(LanguageCode.Arabic, longName, null).Error.Code);
        Assert.Equal(StoresErrorCodes.Profile.DescriptionTooLong, StoreProfile.Create(LanguageCode.Arabic, TestData.Text("اسم"), longText).Error.Code);
    }

    [Fact]
    public void Profile_FirstMissingLanguage()
    {
        Assert.Equal(LanguageCode.English, TestData.ArabicProfile().FirstMissingLanguage(LanguageCode.Defaults));
        Assert.Null(TestData.FullProfile().FirstMissingLanguage(LanguageCode.Defaults));
    }

    [Theory]
    [InlineData("+201001234567", "Sharm")]
    [InlineData("122", "Police station, Hadaba")]
    public void Contact_AcceptsValidValues(string phone, string address) =>
        Assert.True(DirectContact.Create(phone, address).IsSuccess);

    [Theory]
    [InlineData(null, "Sharm")]
    [InlineData("12", "Sharm")]
    [InlineData("12a45", "Sharm")]
    [InlineData("20+100", "Sharm")]
    [InlineData("122", "  ")]
    public void Contact_RejectsInvalidValues(string? phone, string address) =>
        Assert.Equal(StoresErrorCodes.Contact.Invalid, DirectContact.Create(phone, address).Error.Code);

    [Theory]
    [InlineData(91, 0)]
    [InlineData(-91, 0)]
    [InlineData(0, 181)]
    [InlineData(0, -181)]
    [InlineData(double.NaN, 0)]
    public void Location_RejectsOutOfRangeCoordinates(double latitude, double longitude) =>
        Assert.Equal(StoresErrorCodes.Location.Invalid, StoreLocation.Create(latitude, longitude, null).Error.Code);

    [Fact]
    public void Location_TrimsTheAddress_AndLimitsItsLength()
    {
        Assert.Equal("Naama", StoreLocation.Create(27.9, 34.3, "  Naama ").Value.Address);
        Assert.Null(StoreLocation.Create(27.9, 34.3, " ").Value.Address);
        Assert.True(StoreLocation.Create(27.9, 34.3, new string('a', StoreLocation.MaxAddressLength + 1)).IsFailure);
    }
}
