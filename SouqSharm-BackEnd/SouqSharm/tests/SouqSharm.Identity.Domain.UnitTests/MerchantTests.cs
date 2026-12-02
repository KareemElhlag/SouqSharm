using SouqSharm.Identity.Domain.Merchants;
using SouqSharm.Identity.Domain.Users;
using SouqSharm.Identity.Domain.ValueObjects;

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
}
