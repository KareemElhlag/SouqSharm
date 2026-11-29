using SouqSharm.Identity.Domain.Errors;
using SouqSharm.Identity.Domain.ValueObjects;

namespace SouqSharm.Identity.Domain.UnitTests;

public sealed class ValueObjectTests
{
    [Fact]
    public void Email_IsTrimmed_AndComparedCaseInsensitively()
    {
        var a = Email.Create("  Ahmed@Example.com ").Value;
        var b = Email.Create("ahmed@example.com").Value;

        Assert.Equal("Ahmed@example.com", a.Value); // domain lower-cased, local part kept
        Assert.Equal("AHMED@EXAMPLE.COM", a.Normalized);
        Assert.Equal(a, b);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("not-an-email")]
    [InlineData("a@b")]
    public void Email_Invalid_IsRejected(string? value)
    {
        Assert.Equal(IdentityErrorCodes.Email.Invalid, Email.Create(value).Error.Code);
    }

    [Theory]
    [InlineData("+20 100 123 4567", "+201001234567")]
    [InlineData("00201001234567", "+201001234567")]
    [InlineData("+7 (912) 345-67-89", "+79123456789")]
    public void PhoneNumber_IsNormalizedToE164(string input, string expected)
    {
        Assert.Equal(expected, PhoneNumber.Create(input).Value.Value);
    }

    [Theory]
    [InlineData("01001234567")]
    [InlineData("+0123")]
    [InlineData("")]
    public void PhoneNumber_LocalOrInvalid_IsRejected(string input)
    {
        Assert.Equal(IdentityErrorCodes.Phone.Invalid, PhoneNumber.Create(input).Error.Code);
    }

    [Fact]
    public void StoreNumber_IsGeneratedFromSequence_AndParsed()
    {
        Assert.Equal("SS-104382", StoreNumber.FromSequence(104382).Value);
        Assert.Equal("SS-000007", StoreNumber.FromSequence(7).Value);
        Assert.Equal(StoreNumber.FromSequence(104382), StoreNumber.Create("ss-104382").Value);
        Assert.Equal(IdentityErrorCodes.StoreNumber.Invalid, StoreNumber.Create("104382").Error.Code);
    }

    [Theory]
    [InlineData("Retail", "retail")]
    [InlineData("car-rental", "car-rental")]
    public void ActivityCode_IsNormalized(string input, string expected)
    {
        Assert.Equal(expected, ActivityCode.Create(input).Value.Value);
    }

    [Theory]
    [InlineData("1retail")]
    [InlineData("hotel_rooms")]
    [InlineData("x")]
    public void ActivityCode_Invalid_IsRejected(string input)
    {
        Assert.Equal(IdentityErrorCodes.Activity.InvalidCode, ActivityCode.Create(input).Error.Code);
    }

    [Fact]
    public void PersonName_RequiresBothParts()
    {
        Assert.Equal("Ahmed Ali", PersonName.Create(" Ahmed ", "Ali").Value.FullName);
        Assert.Equal(IdentityErrorCodes.Name.Invalid, PersonName.Create("Ahmed", " ").Error.Code);
    }
}
