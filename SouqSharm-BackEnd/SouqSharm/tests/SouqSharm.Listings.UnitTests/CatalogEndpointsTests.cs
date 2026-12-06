using SouqSharm.Listings.Application.Catalog;
using SouqSharm.Listings.Application.Offers;
using SouqSharm.Listings.Application.Products;
using SouqSharm.Listings.Domain.Categories;
using SouqSharm.Listings.Domain.Errors;
using SouqSharm.Listings.Domain.Products;
using SouqSharm.SharedKernel.Domain;

namespace SouqSharm.Listings.UnitTests;

public sealed class ProductChangesTests
{
    [Fact]
    public void UpdateVariant_ChangesTheOptions_AndSendsTheProductBackToPending()
    {
        var product = Data.Approved(stock: 0);
        var red = product.AddVariant("Red", "M", null, 2, Data.Merchant, Data.Now).Value;
        var blue = product.AddVariant("Blue", "M", null, 0, Data.Merchant, Data.Now).Value;
        product.Approve(Data.FullContent(), SouqSharm.SharedKernel.Primitives.LanguageCode.Defaults, Data.Staff, Data.Now);

        var duplicate = product.UpdateVariant(blue, "Red", "M", null, Data.Now);
        var changed = product.UpdateVariant(red, "Dark red", "M", Sku.Create("TS-RED").Value, Data.Now);

        Assert.Equal(ListingsErrorCodes.Variant.Duplicate, duplicate.Error.Code);
        Assert.True(changed.IsSuccess);
        var variant = Assert.Single(product.Variants, v => v.Id == red);
        Assert.Equal(("Dark red", 2, "TS-RED"), (variant.Color, variant.Stock, variant.Sku!.Value));
        Assert.Equal(ApprovalState.Pending, product.Approval.State);
    }

    [Fact]
    public void Unarchive_OnlyAnArchivedProduct_AndItWaitsForTheTeam()
    {
        var product = Data.Approved();

        Assert.Equal(ListingsErrorCodes.Product.NotArchived, product.Unarchive(Data.Now).Error.Code);
        product.Archive(Data.Now);
        Assert.True(product.Unarchive(Data.Now).IsSuccess);

        Assert.False(product.IsArchived);
        Assert.Equal(ApprovalState.Pending, product.Approval.State);
        Assert.False(product.IsVisible);
    }

    [Fact]
    public void SearchText_HasTheNamesInEveryLanguage_AndTheSku()
    {
        var product = Data.Approved(sku: "TS-1");

        foreach (var name in product.Content.Name.Values.Values)
        {
            Assert.Contains(name.ToLowerInvariant(), product.SearchText, StringComparison.Ordinal);
        }

        Assert.Contains("ts-1", product.SearchText, StringComparison.Ordinal);
    }

    [Fact]
    public void CategoryTree_IncludesEveryLevelBelow()
    {
        var root = Data.Category();
        var child = ProductCategory.Create("shirts", Data.Ar("قمصان"), root, Data.Now).Value;
        var grandChild = ProductCategory.Create("polo", Data.Ar("بولو"), child, Data.Now).Value;
        var other = ProductCategory.Create("shoes", Data.Ar("أحذية"), null, Data.Now).Value;

        var ids = CategoryTree.WithDescendants([root, child, grandChild, other], root.Id);

        Assert.Equal(3, ids.Count);
        Assert.DoesNotContain(other.Id, ids);
    }
}

public sealed class ProductMediaAndCatalogTests
{
    private const string Key = "product-media/2026/12/0197c1d2e3f4a5b6c7d8e9f0a1b2c3d4.png";
    private readonly FakeProducts _products = new();
    private readonly FakeStores _stores = new();
    private readonly FakeUnitOfWork _unitOfWork = new();
    private readonly FakeFiles _files = new();

    [Fact]
    public async Task AddMedia_ClaimsTheMerchantsUpload_AndRemove_ReleasesIt()
    {
        _stores.Add(Data.Merchant, storeId: Data.StoreId);
        var product = Data.Approved();
        _products.Add(product);
        _files.Upload(Data.Merchant, Key);
        var add = new AddProductMediaHandler(_stores, _products, _unitOfWork, _files, new FakeClock());
        var remove = new RemoveProductMediaHandler(_stores, _products, _unitOfWork, _files, new FakeClock());

        var added = await add.HandleAsync(new AddProductMediaCommand(Data.Merchant, product.Id.Value, Key, "image", 0), CancellationToken.None);
        var removed = await remove.HandleAsync(new RemoveProductMediaCommand(Data.Merchant, product.Id.Value, Key), CancellationToken.None);

        Assert.True(added.IsSuccess);
        Assert.Equal(Key, Assert.Single(_files.Claimed));
        Assert.True(removed.IsSuccess);
        Assert.Equal(Key, Assert.Single(_files.Released));
    }

    [Fact]
    public async Task AddMedia_RefusesSomebodyElsesUpload()
    {
        _stores.Add(Data.Merchant, storeId: Data.StoreId);
        var product = Data.Approved();
        _products.Add(product);
        _files.Upload(Guid.NewGuid(), Key);
        var add = new AddProductMediaHandler(_stores, _products, _unitOfWork, _files, new FakeClock());

        var added = await add.HandleAsync(new AddProductMediaCommand(Data.Merchant, product.Id.Value, Key, "image", 0), CancellationToken.None);

        Assert.Equal("STG.File.NotOwner", added.Error.Code);
        Assert.Equal(0, _unitOfWork.Saves);
    }

    [Fact]
    public async Task PublicProduct_ShowsOnlyVisibleProducts_OfStoresThatCanSell()
    {
        _stores.Add(Data.Merchant, storeId: Data.StoreId);
        var visible = Data.Approved(stock: 3);
        var pending = Data.Pending();
        _products.Add(visible);
        _products.Add(pending);
        var handler = new GetPublicProductHandler(_products, new OfferPricing(new FakeOffers()), _stores, _files, new FakeClock());

        var shown = await handler.HandleAsync(new GetPublicProductQuery(visible.Id.Value), CancellationToken.None);
        var hidden = await handler.HandleAsync(new GetPublicProductQuery(pending.Id.Value), CancellationToken.None);

        Assert.True(shown.IsSuccess);
        Assert.Equal((100m, 0m, 100m, true), (shown.Value.Price, shown.Value.Discount, shown.Value.FinalPrice, shown.Value.InStock));
        Assert.Equal(ListingsErrorCodes.Product.NotFound, hidden.Error.Code);
    }

    [Fact]
    public async Task PublicProduct_OfAStoreThatCannotSell_IsNotFound()
    {
        _stores.Add(Data.Merchant, canSell: false, storeId: Data.StoreId);
        var product = Data.Approved();
        _products.Add(product);
        var handler = new GetPublicProductHandler(_products, new OfferPricing(new FakeOffers()), _stores, _files, new FakeClock());

        var result = await handler.HandleAsync(new GetPublicProductQuery(product.Id.Value), CancellationToken.None);

        Assert.Equal(ListingsErrorCodes.Product.NotFound, result.Error.Code);
    }
}
