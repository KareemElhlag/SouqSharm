using SouqSharm.SharedKernel.Errors;
using SouqSharm.SharedKernel.Primitives;
using SouqSharm.Stores.Application.Stores;
using SouqSharm.Stores.Contracts;
using SouqSharm.Stores.Domain.Errors;
using SouqSharm.Stores.Domain.Notifications;
using SouqSharm.Stores.Domain.Stores;

namespace SouqSharm.Stores.Application.UnitTests;

public sealed class StoreUseCaseTests
{
    private readonly FakeStores _stores = new();
    private readonly FakeCategories _categories = new();
    private readonly FakeUnitOfWork _unitOfWork = new();

    [Fact]
    public async Task CreateStore_UsesTheSequence_AndTheCategoryDefaults()
    {
        var category = Data.Restaurants();
        _categories.Add(category);
        var handler = new CreateStoreHandler(_stores, _categories, new FakeSequence(), _unitOfWork, new FakeClock(), SupportedLanguages.Default);

        var result = await handler.HandleAsync(new CreateStoreCommand(category.Id.Value, "EGP", "ar", "مطعم البحر", null, Data.Staff), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal("SS-100001", result.Value.StoreNumber);
        var store = Assert.Single(_stores.Items);
        Assert.Equal(StoreStatus.Draft, store.Status);
        Assert.Equal(category.DefaultCapabilities, store.Capabilities);
        Assert.NotNull(store.PendingProfileEdit);
    }

    [Theory]
    [InlineData("XYZ", "ar", SharedKernelErrorCodes.Currency.NotSupported)]
    [InlineData("EGP", "fr", StoresErrorCodes.Profile.LanguageUnsupported)]
    public async Task CreateStore_RefusesBadCurrencyOrLanguage(string currency, string language, string code)
    {
        var category = Data.Restaurants();
        _categories.Add(category);
        var handler = new CreateStoreHandler(_stores, _categories, new FakeSequence(), _unitOfWork, new FakeClock(), SupportedLanguages.Default);

        var result = await handler.HandleAsync(new CreateStoreCommand(category.Id.Value, currency, language, "x", null, Data.Staff), CancellationToken.None);

        Assert.Equal(code, result.Error.Code);
        Assert.Empty(_stores.Items);
    }

    [Fact]
    public async Task ApproveProfile_TakesTranslationsByIsoCode()
    {
        var store = Data.Draft();
        _stores.Add(store);
        var handler = new ApproveStoreProfileHandler(_stores, _unitOfWork, new FakeClock(), SupportedLanguages.Default);
        var names = new Dictionary<string, string> { ["ar"] = "مطعم", ["en"] = "Restaurant", ["ru"] = "Ресторан" };

        var missing = await handler.HandleAsync(new ApproveStoreProfileCommand(store.Id.Value, store.PendingProfileEdit!.Id, new Dictionary<string, string> { ["ar"] = "مطعم" }, null, Data.Staff), CancellationToken.None);
        var approved = await handler.HandleAsync(new ApproveStoreProfileCommand(store.Id.Value, store.PendingProfileEdit!.Id, names, null, Data.Staff), CancellationToken.None);

        Assert.Equal(StoresErrorCodes.Profile.TranslationMissing, missing.Error.Code);
        Assert.True(approved.IsSuccess);
        Assert.Equal("Restaurant", store.Profile!.Name.Get(LanguageCode.English));
    }

    [Fact]
    public async Task AConfiguredLanguage_IsAcceptedAsSource_AndRequiredAtApproval()
    {
        var withGerman = SupportedLanguages.From(["ar", "en", "ru", "de"]);
        var category = Data.Restaurants();
        _categories.Add(category);
        var create = new CreateStoreHandler(_stores, _categories, new FakeSequence(), _unitOfWork, new FakeClock(), withGerman);
        var approve = new ApproveStoreProfileHandler(_stores, _unitOfWork, new FakeClock(), withGerman);
        var store = Data.Draft();
        _stores.Add(store);
        var threeNames = new Dictionary<string, string> { ["ar"] = "مطعم", ["en"] = "Restaurant", ["ru"] = "Ресторан" };

        var created = await create.HandleAsync(new CreateStoreCommand(category.Id.Value, "EGP", "de", "Restaurant", null, Data.Staff), CancellationToken.None);
        var missing = await approve.HandleAsync(new ApproveStoreProfileCommand(store.Id.Value, store.PendingProfileEdit!.Id, threeNames, null, Data.Staff), CancellationToken.None);
        var approved = await approve.HandleAsync(new ApproveStoreProfileCommand(store.Id.Value, store.PendingProfileEdit!.Id, new Dictionary<string, string>(threeNames) { ["de"] = "Gaststätte" }, null, Data.Staff), CancellationToken.None);

        Assert.True(created.IsSuccess);
        Assert.Equal(StoresErrorCodes.Profile.TranslationMissing, missing.Error.Code);
        Assert.True(approved.IsSuccess);
        Assert.True(LanguageCode.TryParse("de", out var german));
        Assert.Equal("Gaststätte", store.Profile!.Name.Get(german));
    }

    [Fact]
    public async Task StoreDirectory_TellsWhetherTheStoreCanSellProducts()
    {
        var owner = Guid.CreateVersion7();
        var active = Data.Active(owner);
        var draft = Data.Draft(number: 100_777);
        _stores.Add(active);
        _stores.Add(draft);
        var directory = new StoreDirectory(_stores);

        var byOwner = await directory.GetByOwnerAsync(owner, TestContext.Current.CancellationToken);
        var many = await directory.GetManyAsync([active.Id.Value, draft.Id.Value], TestContext.Current.CancellationToken);

        Assert.Equal((StoreState.Active, true, "EGP"), (byOwner!.State, byOwner.CanSellProducts, byOwner.CurrencyCode));
        Assert.Contains(many, s => s.StoreId == draft.Id.Value && !s.CanSellProducts && s.Name is null);
    }

    [Fact]
    public async Task ProfileDecisions_NotifyTheLinkedOwner_InApp()
    {
        var owner = Guid.CreateVersion7();
        var approvedStore = Data.Draft();
        approvedStore.LinkOwner(owner, Data.Staff, Data.Now);
        var rejectedStore = Data.Draft(number: 100_601);
        rejectedStore.LinkOwner(Guid.CreateVersion7(), Data.Staff, Data.Now);
        _stores.Add(approvedStore);
        _stores.Add(rejectedStore);
        var notifications = new FakeNotifications();
        var names = new Dictionary<string, string> { ["ar"] = "مطعم", ["en"] = "Restaurant", ["ru"] = "Ресторан" };

        approvedStore.ClearDomainEvents();
        rejectedStore.ClearDomainEvents();
        var approved = await new ApproveStoreProfileHandler(_stores, _unitOfWork, new FakeClock(), SupportedLanguages.Default)
            .HandleAsync(new ApproveStoreProfileCommand(approvedStore.Id.Value, approvedStore.PendingProfileEdit!.Id, names, null, Data.Staff), CancellationToken.None);
        var rejected = await new RejectStoreProfileHandler(_stores, _unitOfWork, new FakeClock())
            .HandleAsync(new RejectStoreProfileCommand(rejectedStore.Id.Value, rejectedStore.PendingProfileEdit!.Id, " Blurry name ", Data.Staff), CancellationToken.None);
        await NoticeDelivery.DeliverAsync(notifications, _stores, approvedStore, rejectedStore);

        Assert.True(approved.IsSuccess);
        Assert.True(rejected.IsSuccess);
        Assert.Collection(
            notifications.Sent,
            first => Assert.Equal((owner, StoresNotifications.ProfileApproved, "SS-100500"), (first.RecipientUserId, first.TemplateKey, first.Parameters["number"])),
            second => Assert.Equal((StoresNotifications.ProfileRejected, "Blurry name"), (second.TemplateKey, second.Parameters["reason"])));
    }

    [Fact]
    public async Task ProfileDecision_OnAStoreWithoutAnOwner_SendsNothing()
    {
        var store = Data.Draft();
        _stores.Add(store);
        var notifications = new FakeNotifications();

        store.ClearDomainEvents();
        var rejected = await new RejectStoreProfileHandler(_stores, _unitOfWork, new FakeClock())
            .HandleAsync(new RejectStoreProfileCommand(store.Id.Value, store.PendingProfileEdit!.Id, "Blurry name", Data.Staff), CancellationToken.None);
        await NoticeDelivery.DeliverAsync(notifications, _stores, store);

        Assert.True(rejected.IsSuccess);
        Assert.Empty(notifications.Sent);
    }
}
