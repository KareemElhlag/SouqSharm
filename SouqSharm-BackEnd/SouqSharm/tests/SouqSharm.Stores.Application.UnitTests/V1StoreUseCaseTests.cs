using SouqSharm.Stores.Application.Stores;
using SouqSharm.Stores.Domain.Errors;
using SouqSharm.Stores.Domain.Notifications;
using SouqSharm.Stores.Domain.Stores;

namespace SouqSharm.Stores.Application.UnitTests;

/// <summary>v1 close-out: public address visibility and the transfer notices.</summary>
public sealed class V1StoreUseCaseTests
{
    private readonly FakeStores _stores = new();
    private readonly FakeAccounts _accounts = new();
    private readonly FakeUnitOfWork _unitOfWork = new();
    private readonly FakeNotifications _notifications = new();

    private TransferStoreOwnerHandler Transfer() => new(_stores, _accounts, _unitOfWork, new FakeClock());

    [Fact]
    public async Task PublicStore_ShowsThePin_ButTheWrittenAddressOnlyOncePublished()
    {
        var store = Data.Active(_accounts.AddMerchant());
        store.SetLocation(StoreLocation.Create(27.91, 34.33, "12 Peace Road").Value);
        _stores.Add(store);
        var handler = new GetPublicStoreHandler(_stores, new FakeFiles());

        var hidden = await handler.HandleAsync(new GetPublicStoreQuery(store.Id.Value), CancellationToken.None);
        store.SetAddressPublished(true, Data.Staff, Data.Now);
        var shown = await handler.HandleAsync(new GetPublicStoreQuery(store.Id.Value), CancellationToken.None);

        Assert.Equal(27.91, hidden.Value.Location!.Latitude);
        Assert.Null(hidden.Value.Location.Address);
        Assert.Equal("12 Peace Road", shown.Value.Location!.Address);
    }

    [Fact]
    public async Task Transfer_NotifiesTheNewOwner_AndThePreviousOne()
    {
        var previous = _accounts.AddMerchant();
        var store = Data.Active(previous);
        _stores.Add(store);
        var next = _accounts.AddMerchant();
        store.ClearDomainEvents();

        var result = await Transfer().HandleAsync(new TransferStoreOwnerCommand(store.Id.Value, next, Data.Staff), CancellationToken.None);
        await NoticeDelivery.DeliverAsync(_notifications, _stores, store);

        Assert.True(result.IsSuccess);
        Assert.Contains(_notifications.Sent, n => n.RecipientUserId == next && n.TemplateKey == StoresNotifications.OwnerLinked);
        Assert.Contains(_notifications.Sent, n => n.RecipientUserId == previous && n.TemplateKey == StoresNotifications.OwnerRemoved
            && n.Parameters["number"] == store.Number.Value);
    }

    [Fact]
    public async Task Transfer_ToAMerchantWhoOwnsAnotherStore_ChangesNothing_AndNotifiesNobody()
    {
        var previous = _accounts.AddMerchant();
        var store = Data.Active(previous);
        _stores.Add(store);
        var busy = _accounts.AddMerchant();
        _stores.Add(Data.Active(busy));
        var id = store.Id;

        var result = await Transfer().HandleAsync(new TransferStoreOwnerCommand(store.Id.Value, busy, Data.Staff), CancellationToken.None);

        Assert.Equal(StoresErrorCodes.Owner.MerchantHasStore, result.Error.Code);
        Assert.Equal(previous, store.Owner!.UserId);
        Assert.Equal(id, store.Id);
        Assert.Empty(_notifications.Sent);
    }

    [Fact]
    public async Task StaffProfile_OnAStoreWithAnOwner_Answers409()
    {
        var store = Data.Active(_accounts.AddMerchant());
        _stores.Add(store);
        var handler = new SetStoreProfileHandler(_stores, _unitOfWork, new FakeClock(), SouqSharm.SharedKernel.Primitives.SupportedLanguages.Default);

        var result = await handler.HandleAsync(
            new SetStoreProfileCommand(store.Id.Value, "en", new Dictionary<string, string> { ["ar"] = "س", ["en"] = "S", ["ru"] = "С" }, null, Data.Staff),
            CancellationToken.None);

        Assert.Equal(StoresErrorCodes.Profile.StoreHasOwner, result.Error.Code);
    }
}
