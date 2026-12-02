using SouqSharm.Stores.Domain.Errors;
using SouqSharm.Stores.Domain.Stores;

namespace SouqSharm.Stores.Domain.UnitTests;

public sealed class StoreOwnerTests
{
    [Fact]
    public void LinkOwner_RecordsWhoLinkedWhom()
    {
        var store = TestData.Draft();
        store.ClearDomainEvents();

        Assert.True(store.LinkOwner(TestData.Merchant, TestData.Staff, TestData.Now).IsSuccess);

        var owner = store.Owner!;
        Assert.Equal((TestData.Merchant, StoreRole.Owner, TestData.Staff, TestData.Now), (owner.UserId, owner.Role, owner.LinkedBy, owner.LinkedAtUtc));
        Assert.Equal(TestData.Merchant, Assert.IsType<StoreOwnerLinked>(Assert.Single(store.DomainEvents)).UserId);
    }

    [Fact]
    public void LinkOwner_OnlyOneOwner()
    {
        var store = TestData.Draft();
        store.LinkOwner(TestData.Merchant, TestData.Staff, TestData.Now);

        Assert.Equal(StoresErrorCodes.Owner.AlreadyLinked, store.LinkOwner(Guid.NewGuid(), TestData.Staff, TestData.Now).Error.Code);
        Assert.Single(store.Members);
    }

    [Fact]
    public void LinkOwner_RejectsAnEmptyUserId() =>
        Assert.Throws<ArgumentOutOfRangeException>(() => TestData.Draft().LinkOwner(Guid.Empty, TestData.Staff, TestData.Now));

    [Fact]
    public void UnlinkOwner_NeedsAnOwner_AndIsRefusedWhileActive()
    {
        Assert.Equal(StoresErrorCodes.Owner.NotLinked, TestData.Draft().UnlinkOwner(TestData.Staff, TestData.Now).Error.Code);

        var active = TestData.Active();
        Assert.Equal(StoresErrorCodes.Owner.RequiredWhileActive, active.UnlinkOwner(TestData.Staff, TestData.Now).Error.Code);
        Assert.NotNull(active.Owner);
    }

    [Fact]
    public void UnlinkOwner_OnADraft_RemovesTheMembership()
    {
        var store = TestData.Draft();
        store.LinkOwner(TestData.Merchant, TestData.Staff, TestData.Now);
        store.ClearDomainEvents();

        Assert.True(store.UnlinkOwner(TestData.Staff, TestData.Now).IsSuccess);

        Assert.Null(store.Owner);
        Assert.IsType<StoreOwnerUnlinked>(Assert.Single(store.DomainEvents));
    }

    [Fact]
    public void TransferOwner_SwapsTheOwner_EvenWhileActive()
    {
        var store = TestData.Active();
        var newOwner = Guid.NewGuid();

        Assert.True(store.TransferOwner(newOwner, TestData.Staff, TestData.Now).IsSuccess);

        Assert.Equal(newOwner, store.Owner!.UserId);
        Assert.Single(store.Members);
        Assert.True(store.IsActive);
        Assert.Collection(store.DomainEvents,
            e => Assert.Equal(TestData.Merchant, Assert.IsType<StoreOwnerUnlinked>(e).UserId),
            e => Assert.Equal(newOwner, Assert.IsType<StoreOwnerLinked>(e).UserId));
    }

    [Fact]
    public void TransferOwner_NeedsAnOwner_AndADifferentUser()
    {
        Assert.Equal(StoresErrorCodes.Owner.NotLinked, TestData.Draft().TransferOwner(Guid.NewGuid(), TestData.Staff, TestData.Now).Error.Code);
        Assert.Equal(StoresErrorCodes.Owner.AlreadyLinked, TestData.Active().TransferOwner(TestData.Merchant, TestData.Staff, TestData.Now).Error.Code);
    }
}
