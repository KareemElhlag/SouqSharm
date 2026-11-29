using SouqSharm.Identity.Domain.Errors;
using SouqSharm.Identity.Domain.Stores;
using SouqSharm.Identity.Domain.ValueObjects;
using SouqSharm.SharedKernel.Primitives;

namespace SouqSharm.Identity.Domain.UnitTests;

/// <summary>Domain rules added for the registration gaps (docs/build/07-registration.md).</summary>
public sealed class RegistrationRulesTests
{
    [Theory]
    [InlineData("a..b@example.com")]
    [InlineData(".a@example.com")]
    [InlineData("a.@example.com")]
    [InlineData("a b@example.com")]
    [InlineData("ab@exаmple.com")] // Cyrillic "а" in the domain
    [InlineData("ab@example.c")]
    [InlineData("ab@-example.com")]
    public void Email_StrictFormat(string value) =>
        Assert.Equal(IdentityErrorCodes.Email.Invalid, Email.Create(value).Error.Code);

    [Fact]
    public void Email_LocalPartLongerThan64_IsRejected() =>
        Assert.True(Email.Create(new string('a', 65) + "@example.com").IsFailure);

    [Fact]
    public void Email_AcceptsPlusAddressing_AndExposesTheDomain()
    {
        var email = Email.Create("Mona+shop@Gmail.COM").Value;

        Assert.Equal("Mona+shop@gmail.com", email.Value);
        Assert.Equal("gmail.com", email.Domain);
    }

    [Theory]
    [InlineData("Mo\u202Ena")]  // right-to-left override
    [InlineData("Mo\u200Bna")]  // zero-width space
    [InlineData("Mo\u0000na")]  // control
    public void PersonName_WithHiddenCharacters_IsRejected(string first) =>
        Assert.Equal(IdentityErrorCodes.Text.InvalidCharacters, PersonName.Create(first, "Hassan").Error.Code);

    [Fact]
    public void PersonName_ArabicAndRussian_AreFine()
    {
        Assert.True(PersonName.Create("منى", "حسن").IsSuccess);
        Assert.True(PersonName.Create("Мона", "Хасан").IsSuccess);
    }

    [Theory]
    [InlineData("SouqSharm")]
    [InlineData("Souq-Sharm Shop")]
    [InlineData("سوق شرم")]
    [InlineData("الإدارة")]
    [InlineData("ادارة المنصة")]
    [InlineData("Official Store")]
    [InlineData("Поддержка")]
    public void StoreName_Reserved(string name) =>
        Assert.True(StoreNamePolicy.IsReserved(LocalizedText.Create(LanguageCode.Arabic, name).Value));

    [Theory]
    [InlineData("مطعم منى")]
    [InlineData("Sharm Diving Center")]
    [InlineData("Naama Bay Market")]
    [InlineData("Badminton Club")]
    public void StoreName_Normal(string name) =>
        Assert.False(StoreNamePolicy.IsReserved(LocalizedText.Create(LanguageCode.English, name).Value));

    [Fact]
    public void Store_CannotRegister_OrRename_WithAReservedName()
    {
        var reserved = LocalizedText.Create(LanguageCode.English, "SouqSharm Support").Value;

        var register = Store.Register(
            Email.Create("s@example.com").Value, PhoneNumber.Create("+201001234567").Value, "hash", LanguageCode.Arabic,
            StoreNumber.FromSequence(100001), reserved, "Owner", TestData.Activity("retail"), TestData.Now);
        Assert.Equal(StoreErrors.NameReserved, register.Error);

        Assert.Equal(StoreErrors.NameReserved, TestData.NewStore().Rename(reserved).Error);
    }

    [Fact]
    public void Store_OwnerName_WithHiddenCharacters_IsRejected()
    {
        var result = Store.Register(
            Email.Create("s@example.com").Value, PhoneNumber.Create("+201001234567").Value, "hash", LanguageCode.Arabic,
            StoreNumber.FromSequence(100001), LocalizedText.Create(LanguageCode.Arabic, "محل").Value, "Own\u200Ber",
            TestData.Activity("retail"), TestData.Now);

        Assert.Equal(IdentityErrorCodes.Store.OwnerNameInvalid, result.Error.Code);
    }

    [Fact]
    public void User_AcceptTerms_RecordsVersionAndTime_AndNewUserIsNotVerified()
    {
        var user = TestData.NewIndividual();
        user.AcceptTerms(" 2026-11 ", TestData.Now);

        Assert.Equal("2026-11", user.AcceptedTermsVersion);
        Assert.Equal(TestData.Now, user.TermsAcceptedAtUtc);
        Assert.False(user.IsVerified);

        user.ConfirmPhone();
        Assert.True(user.IsVerified);
    }

    [Fact]
    public void User_NotYetSaved_IsNeverAnAbandonedRegistration() =>
        Assert.False(TestData.NewIndividual().IsAbandonedRegistration(TestData.Now.AddYears(1), TimeSpan.FromDays(7)));
}
