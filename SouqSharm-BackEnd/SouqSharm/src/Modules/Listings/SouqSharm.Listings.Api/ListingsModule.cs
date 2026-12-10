using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using SouqSharm.Api.Shared.Modules;
using SouqSharm.Api.Shared.Validation;
using SouqSharm.Listings.Application.Categories;
using SouqSharm.Listings.Application.Offers;
using SouqSharm.Listings.Application.Products;
using SouqSharm.Listings.Application.Stock;
using SouqSharm.Listings.Application.Validation;
using SouqSharm.Listings.Infrastructure;

namespace SouqSharm.Listings.Api;

/// <summary>
/// Listings: products (variants, extras, photos, stock), offers and product categories, with team approval.
/// Needs Stores (IStoreDirectory) and Storage (IStoredObjects). Details: docs/build/18-marketplace-endpoints.md.
/// </summary>
public sealed class ListingsModule : IModule
{
    public string Name => "Listings";

    public void AddServices(IServiceCollection services, IConfiguration configuration)
    {
        services.AddListingsModule(configuration);
        services.AddMessageValidator<CreateProductCategoryCommand, CreateProductCategoryCommandValidator>();
        services.AddMessageValidator<UpdateProductCategoryCommand, UpdateProductCategoryCommandValidator>();
        services.AddMessageValidator<CreateProductCommand, CreateProductCommandValidator>();
        services.AddMessageValidator<UpdateProductCommand, UpdateProductCommandValidator>();
        services.AddMessageValidator<AddVariantCommand, AddVariantCommandValidator>();
        services.AddMessageValidator<UpdateVariantCommand, UpdateVariantCommandValidator>();
        services.AddMessageValidator<AddExtraCommand, AddExtraCommandValidator>();
        services.AddMessageValidator<UpdateExtraCommand, UpdateExtraCommandValidator>();
        services.AddMessageValidator<AddProductMediaCommand, AddProductMediaCommandValidator>();
        services.AddMessageValidator<ApproveProductCommand, ApproveProductCommandValidator>();
        services.AddMessageValidator<RejectProductCommand, RejectProductCommandValidator>();
        services.AddMessageValidator<CreateOfferCommand, CreateOfferCommandValidator>();
        services.AddMessageValidator<ChangeOfferCommand, ChangeOfferCommandValidator>();
        services.AddMessageValidator<RejectOfferCommand, RejectOfferCommandValidator>();
        services.AddMessageValidator<ListAllOffersQuery, ListAllOffersQueryValidator>();
        services.AddMessageValidator<ListAllProductsQuery, ListAllProductsQueryValidator>();
        services.AddMessageValidator<ImportStockFileCommand, ImportStockFileCommandValidator>();
        services.AddMessageValidator<SyncInventoryCommand, SyncInventoryCommandValidator>();
        services.AddMessageValidator<UpdateStockCommand, UpdateStockCommandValidator>();
    }
}
