using SouqSharm.Identity.Domain.Errors;
using SouqSharm.Identity.Domain.Merchants;
using SouqSharm.Identity.Domain.Users;
using SouqSharm.Identity.Domain.ValueObjects;
using SouqSharm.SharedKernel.Primitives;

namespace SouqSharm.Identity.Domain.UnitTests;

public sealed class MerchantTests
{
    [Fact]
    public void Register_CreatesAnActiveMerchantAccount()
    {
        var merchant = TestData.NewMerchant();

        Assert.Equal(AccountType.Merchant, merchant.AccountType);
        Assert.Equal(UserStatus.Active, merchant.Status);
        Assert.Equal("Mona Hassan", merchant.DisplayName);
        Assert.False(merchant.IsVerified);
        Assert.IsType<MerchantRegistered>(Assert.Single(merchant.DomainEvents));
    }

    [Fact]
    public void Rename_ChangesTheName()
    {
        var merchant = TestData.NewMerchant();

        merchant.Rename(PersonName.Create("Mona", "Adel").Value);

        Assert.Equal("Mona Adel", merchant.DisplayName);
    }

    [Fact]
    public void Merchant_CanBeSuspendedLikeAnyAccount()
    {
        var merchant = TestData.NewMerchant();

        Assert.True(merchant.Suspend("fake documents", TestData.Staff, TestData.Now).IsSuccess);
        Assert.Equal(UserStatus.Suspended, merchant.Status);
    }

    [Fact]
    public void Register_WithPhoneOnly_OrEmailOnly_Works()
    {
        var phoneOnly = Merchant.Register(null, PhoneNumber.Create("+201005551234").Value, "hash", PersonName.Create("Mona", "Hassan").Value, LanguageCode.Arabic, TestData.Now);
        var emailOnly = Merchant.Register(Email.Create("m@example.com").Value, null, "hash", PersonName.Create("Mona", "Hassan").Value, LanguageCode.Arabic, TestData.Now);

        Assert.True(phoneOnly.IsSuccess);
        Assert.Null(phoneOnly.Value.Email);
        Assert.True(emailOnly.IsSuccess);
        Assert.Null(emailOnly.Value.PhoneNumber);
    }

    [Fact]
    public void Register_WithoutEmailAndPhone_IsRefused()
    {
        var result = Merchant.Register(null, null, "hash", PersonName.Create("Mona", "Hassan").Value, LanguageCode.Arabic, TestData.Now);

        Assert.Equal(IdentityErrorCodes.Registration.ContactRequired, result.Error.Code);
        Assert.Equal("email", result.Error.Field);
    }
}
