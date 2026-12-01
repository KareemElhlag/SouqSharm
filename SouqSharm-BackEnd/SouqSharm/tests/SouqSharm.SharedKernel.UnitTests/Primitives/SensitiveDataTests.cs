using SouqSharm.SharedKernel.Primitives;

namespace SouqSharm.SharedKernel.UnitTests.Primitives;

public sealed class SensitiveDataTests
{
    [Theory]
    [InlineData("password")]
    [InlineData("NewPassword")]
    [InlineData("PasswordHash")]
    [InlineData("refreshToken")]
    [InlineData("SecurityStamp")]
    [InlineData("CodeHash")]
    [InlineData("code")]
    [InlineData("Pepper")]
    public void Secrets_AreRedacted(string name) => Assert.Equal(SensitiveData.Redacted, SensitiveData.Protect(name, "value-123"));

    [Theory]
    [InlineData("ActivityCode", "retail")]
    [InlineData("LanguageCode", "ar")]
    [InlineData("StoreNumber", "SS-100001")]
    public void OrdinaryFields_AreKept(string name, string value) => Assert.Equal(value, SensitiveData.Protect(name, value));

    [Theory]
    [InlineData("Email", "mona.hassan@example.com", "mo***@example.com")]
    [InlineData("PhoneNumber", "+201001234567", "+2010*****567")]
    [InlineData("identifier", "mona@example.com", "mo***@example.com")]
    public void ContactData_IsPartlyHidden(string name, string value, string expected) => Assert.Equal(expected, SensitiveData.Protect(name, value));
}
