using SouqSharm.Identity.Contracts;
using SouqSharm.Stores.Application.Stores;
using SouqSharm.Stores.Domain.Errors;
using SouqSharm.Stores.Domain.Notifications;

namespace SouqSharm.Stores.Application.UnitTests;

public sealed class StoreOwnerLinkTests
{
    private readonly FakeStores _stores = new();
    private readonly FakeAccounts _accounts = new();
    private readonly FakeUnitOfWork _unitOfWork = new();
    private readonly FakeNotifications _notifications = new();

    private LinkStoreOwnerHandler Handler() => new(_stores, _accounts, _unitOfWork, new FakeClock());

    [Fact]
    public async Task Link_AnActiveVerifiedMerchant_MakesItTheOwner()
    {
        var store = Data.Draft();
        _stores.Add(store);
        var merchant = _accounts.AddMerchant();

        var result = await Handler().HandleAsync(new LinkStoreOwnerCommand(store.Id.Value, merchant, Data.Staff), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(merchant, store.Owner!.UserId);
        Assert.Equal(1, _unitOfWork.Saves);
    }

    [Fact]
    public async Task Link_RefusesAccountsThatCannotOwnAStore()
    {
        var store = Data.Draft();
        _stores.Add(store);

        var cases = new (Guid UserId, string Code)[]
        {
            (Guid.CreateVersion7(), StoresErrorCodes.Owner.AccountNotFound),
            (_accounts.AddMerchant(kind: AccountKind.Individual), StoresErrorCodes.Owner.NotMerchant),
            (_accounts.AddMerchant(state: AccountState.Suspended), StoresErrorCodes.Owner.AccountInactive),
            (_accounts.AddMerchant(verified: false), StoresErrorCodes.Owner.AccountNotVerified),
        };

        foreach (var (userId, code) in cases)
        {
            var result = await Handler().HandleAsync(new LinkStoreOwnerCommand(store.Id.Value, userId, Data.Staff), CancellationToken.None);
            Assert.Equal(code, result.Error.Code);
        }

        Assert.Null(store.Owner);
        Assert.Equal(0, _unitOfWork.Saves);
    }

    [Fact]
    public async Task Link_OneMerchantOneStore()
    {
        var merchant = _accounts.AddMerchant();
        _stores.Add(Data.Active(merchant));
        var second = Data.Draft(number: 100_501);
        _stores.Add(second);

        var result = await Handler().HandleAsync(new LinkStoreOwnerCommand(second.Id.Value, merchant, Data.Staff), CancellationToken.None);

        Assert.Equal(StoresErrorCodes.Owner.MerchantHasStore, result.Error.Code);
        Assert.Null(second.Owner);
    }

    [Fact]
    public async Task Link_UnknownStore_IsNotFound()
    {
        var result = await Handler().HandleAsync(new LinkStoreOwnerCommand(Guid.CreateVersion7(), _accounts.AddMerchant(), Data.Staff), CancellationToken.None);

        Assert.Equal(StoresErrorCodes.Store.NotFound, result.Error.Code);
    }

    [Fact]
    public async Task Transfer_ChecksTheNewOwnerLikeALink()
    {
        var owner = _accounts.AddMerchant();
        var store = Data.Active(owner);
        _stores.Add(store);
        var handler = new TransferStoreOwnerHandler(_stores, _accounts, _unitOfWork, new FakeClock());

        var refused = await handler.HandleAsync(new TransferStoreOwnerCommand(store.Id.Value, _accounts.AddMerchant(verified: false), Data.Staff), CancellationToken.None);
        var next = _accounts.AddMerchant();
        var moved = await handler.HandleAsync(new TransferStoreOwnerCommand(store.Id.Value, next, Data.Staff), CancellationToken.None);

        Assert.Equal(StoresErrorCodes.Owner.AccountNotVerified, refused.Error.Code);
        Assert.True(moved.IsSuccess);
        Assert.Equal(next, store.Owner!.UserId);
    }

    [Fact]
    public async Task Link_PhoneOnlyMerchant_IsAllowed_TheTeamChecksItOnLinking()
    {
        var store = Data.Draft();
        _stores.Add(store);
        var merchant = _accounts.AddMerchant(verified: false, hasEmail: false);

        var result = await Handler().HandleAsync(new LinkStoreOwnerCommand(store.Id.Value, merchant, Data.Staff), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(merchant, store.Owner!.UserId);
    }

    [Fact]
    public async Task Link_NotifiesTheLinkedMerchant_AndARefusedLink_NotifiesNobody()
    {
        var store = Data.Draft();
        _stores.Add(store);
        var merchant = _accounts.AddMerchant();

        store.ClearDomainEvents();
        var refused = await Handler().HandleAsync(new LinkStoreOwnerCommand(store.Id.Value, Guid.CreateVersion7(), Data.Staff), CancellationToken.None);
        var linked = await Handler().HandleAsync(new LinkStoreOwnerCommand(store.Id.Value, merchant, Data.Staff), CancellationToken.None);
        await NoticeDelivery.DeliverAsync(_notifications, _stores, store);

        Assert.True(refused.IsFailure);
        Assert.True(linked.IsSuccess);
        var notice = Assert.Single(_notifications.Sent);
        Assert.Equal((merchant, StoresNotifications.OwnerLinked, "SS-100500"), (notice.RecipientUserId, notice.TemplateKey, notice.Parameters["number"]));
    }
}
