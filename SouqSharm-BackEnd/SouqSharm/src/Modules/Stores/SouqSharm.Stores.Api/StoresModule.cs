using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using SouqSharm.Api.Shared.Modules;
using SouqSharm.Api.Shared.Validation;
using SouqSharm.Stores.Application.Categories;
using SouqSharm.Stores.Application.Stores;
using SouqSharm.Stores.Application.Validation;
using SouqSharm.Stores.Infrastructure;

namespace SouqSharm.Stores.Api;

/// <summary>
/// Stores: the store aggregate, its owner link, profile and photos with team approval, categories and settings.
/// Needs Identity (accounts), Listings (IStoreListings) and Storage (IStoredObjects). Details: docs/build/18-marketplace-endpoints.md.
/// </summary>
public sealed class StoresModule : IModule
{
    public string Name => "Stores";

    public void AddServices(IServiceCollection services, IConfiguration configuration)
    {
        services.AddStoresModule(configuration);
        services.AddMessageValidator<CreateStoreCategoryCommand, CreateStoreCategoryCommandValidator>();
        services.AddMessageValidator<UpdateStoreCategoryCommand, UpdateStoreCategoryCommandValidator>();
        services.AddMessageValidator<CreateStoreCommand, CreateStoreCommandValidator>();
        services.AddMessageValidator<SubmitStoreProfileCommand, SubmitStoreProfileCommandValidator>();
        services.AddMessageValidator<SetStoreProfileCommand, SetStoreProfileCommandValidator>();
        services.AddMessageValidator<ApproveStoreProfileCommand, ApproveStoreProfileCommandValidator>();
        services.AddMessageValidator<RejectStoreProfileCommand, RejectStoreProfileCommandValidator>();
        services.AddMessageValidator<SuspendStoreCommand, SuspendStoreCommandValidator>();
        services.AddMessageValidator<CloseStoreCommand, CloseStoreCommandValidator>();
        services.AddMessageValidator<SuspendStoreAndOwnerCommand, SuspendStoreAndOwnerCommandValidator>();
        services.AddMessageValidator<RestoreStoreCommand, RestoreStoreCommandValidator>();
        services.AddMessageValidator<RestoreStoreAndOwnerCommand, RestoreStoreAndOwnerCommandValidator>();
        services.AddMessageValidator<ChangeStoreCapabilitiesCommand, ChangeStoreCapabilitiesCommandValidator>();
        services.AddMessageValidator<AddStoreMediaCommand, AddStoreMediaCommandValidator>();
        services.AddMessageValidator<UpdateStoreMediaCommand, UpdateStoreMediaCommandValidator>();
        services.AddMessageValidator<RejectStoreMediaCommand, RejectStoreMediaCommandValidator>();
        services.AddMessageValidator<ListStoresQuery, ListStoresQueryValidator>();
        services.AddMessageValidator<ChangeStoreCurrencyCommand, ChangeStoreCurrencyCommandValidator>();
        services.AddMessageValidator<SetStoreDirectContactCommand, SetStoreDirectContactCommandValidator>();
        services.AddMessageValidator<SetStoreLocationCommand, SetStoreLocationCommandValidator>();
        services.AddMessageValidator<SetMyStoreLocationCommand, SetMyStoreLocationCommandValidator>();
    }
}
