using SouqSharm.Stores.Application.Categories;
using SouqSharm.Stores.Application.Stores;
using SouqSharm.Stores.Domain.Errors;

namespace SouqSharm.Stores.Application.UnitTests;

public sealed class StoreSettingsTests
{
    private readonly FakeStores _stores = new();
    private readonly FakeCategories _categories = new();
    private readonly FakeUnitOfWork _unitOfWork = new();

    [Fact]
    public async Task Currency_IsLocked_OnceTheStoreHasProducts()
    {
        var store = Data.Active(Guid.CreateVersion7());
        _stores.Add(store);
        var locked = new ChangeStoreCurrencyHandler(_stores, new FakeListings(true), _unitOfWork, new FakeClock());
        var free = new ChangeStoreCurrencyHandler(_stores, new FakeListings(false), _unitOfWork, new FakeClock());

        var refused = await locked.HandleAsync(new ChangeStoreCurrencyCommand(store.Id.Value, "USD", Data.Staff), CancellationToken.None);
        var changed = await free.HandleAsync(new ChangeStoreCurrencyCommand(store.Id.Value, "USD", Data.Staff), CancellationToken.None);

        Assert.Equal(StoresErrorCodes.Currency.LockedByListings, refused.Error.Code);
        Assert.True(changed.IsSuccess);
        Assert.Equal("USD", store.Currency.Code);
    }

    [Fact]
    public async Task MerchantLocation_IsSetDirectly_OnlyOnTheirOwnStore()
    {
        var owner = Guid.CreateVersion7();
        var store = Data.Active(owner);
        _stores.Add(store);
        var handler = new SetMyStoreLocationHandler(_stores, _unitOfWork);

        var other = await handler.HandleAsync(new SetMyStoreLocationCommand(Guid.CreateVersion7(), 27.91, 34.33, null), CancellationToken.None);
        var half = await handler.HandleAsync(new SetMyStoreLocationCommand(owner, 27.91, null, null), CancellationToken.None);
        var set = await handler.HandleAsync(new SetMyStoreLocationCommand(owner, 27.91, 34.33, "Naama Bay"), CancellationToken.None);

        Assert.Equal(StoresErrorCodes.Store.NotFound, other.Error.Code);
        Assert.Equal(StoresErrorCodes.Location.Invalid, half.Error.Code);
        Assert.True(set.IsSuccess);
        Assert.Equal((27.91, 34.33), (store.Location!.Latitude, store.Location.Longitude));
    }

    [Fact]
    public async Task Categories_CreateUpdateAndList()
    {
        var create = new CreateStoreCategoryHandler(_categories, _unitOfWork, SouqSharm.SharedKernel.Primitives.SupportedLanguages.Default);
        var update = new UpdateStoreCategoryHandler(_categories, _unitOfWork, SouqSharm.SharedKernel.Primitives.SupportedLanguages.Default);
        var list = new ListStoreCategoriesHandler(_categories);

        var id = await create.HandleAsync(new CreateStoreCategoryCommand("pharmacy", new Dictionary<string, string> { ["ar"] = "صيدلية", ["en"] = "Pharmacy" }, true, 1), CancellationToken.None);
        var updated = await update.HandleAsync(new UpdateStoreCategoryCommand(id.Value, new Dictionary<string, string> { ["en"] = "Pharmacies" }, false, 1), CancellationToken.None);
        var unknownLanguage = await create.HandleAsync(new CreateStoreCategoryCommand("bank", new Dictionary<string, string> { ["fr"] = "Banque" }, false, 1), CancellationToken.None);
        var all = await list.HandleAsync(new ListStoreCategoriesQuery(), CancellationToken.None);

        Assert.True(updated.IsSuccess);
        Assert.Equal(StoresErrorCodes.Profile.LanguageUnsupported, unknownLanguage.Error.Code);
        var pharmacy = Assert.Single(all.Value, c => c.Slug == "pharmacy");
        Assert.Equal(("Pharmacies", false), (pharmacy.Name["en"], pharmacy.AllowsDirectContact));
    }

    private sealed class FakeListings(bool hasProducts) : SouqSharm.Listings.Contracts.IStoreListings
    {
        public Task<bool> HasProductsAsync(Guid storeId, CancellationToken cancellationToken = default) => Task.FromResult(hasProducts);
    }
}
