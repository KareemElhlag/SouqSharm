using SouqSharm.Listings.Contracts;
using SouqSharm.SharedKernel.Abstractions;
using SouqSharm.SharedKernel.Messaging;
using SouqSharm.SharedKernel.Primitives;
using SouqSharm.SharedKernel.Results;
using SouqSharm.Stores.Application.Abstractions;
using SouqSharm.Stores.Domain.Categories;
using SouqSharm.Stores.Domain.Errors;
using SouqSharm.Stores.Domain.Stores;

namespace SouqSharm.Stores.Application.Stores;

/// <summary>PUT api/admin/stores/{id}/category.</summary>
public sealed record ChangeStoreCategoryCommand(Guid StoreId, Guid CategoryId, Guid ActorId) : ICommand, ITransactionalCommand;

/// <summary>PUT api/admin/stores/{id}/currency. Refused once the store has products.</summary>
public sealed record ChangeStoreCurrencyCommand(Guid StoreId, string CurrencyCode, Guid ActorId) : ICommand, ITransactionalCommand;

/// <summary>PUT api/admin/stores/{id}/direct-contact. Both empty clears it; only categories that allow it may have one.</summary>
public sealed record SetStoreDirectContactCommand(Guid StoreId, string? Phone, string? Address, Guid ActorId) : ICommand, ITransactionalCommand;

/// <summary>PUT api/admin/stores/{id}/location (team). No coordinates clears it.</summary>
public sealed record SetStoreLocationCommand(Guid StoreId, double? Latitude, double? Longitude, string? Address, Guid ActorId) : ICommand, ITransactionalCommand;

/// <summary>PUT api/merchant/store/location: the merchant sets the location directly (no approval, decision of 2026-12-05).</summary>
public sealed record SetMyStoreLocationCommand(Guid MerchantId, double? Latitude, double? Longitude, string? Address) : ICommand, ITransactionalCommand;

/// <summary>PUT /api/admin/stores/{id}/address-visibility: staff publish or hide the written address.</summary>
public sealed record SetStoreAddressVisibilityCommand(Guid StoreId, bool Published, Guid ActorId) : ICommand, ITransactionalCommand;

internal static class StoreLocations
{
    public static Result<StoreLocation?> From(double? latitude, double? longitude, string? address)
    {
        if (latitude is null && longitude is null)
        {
            return Result.Success<StoreLocation?>(null);
        }

        if (latitude is null || longitude is null)
        {
            return StoreErrors.LocationInvalid.ForField(latitude is null ? "latitude" : "longitude");
        }

        var location = StoreLocation.Create(latitude.Value, longitude.Value, address);
        if (location.IsFailure)
        {
            return location.Error;
        }

        return location.Value;
    }
}

internal sealed class ChangeStoreCategoryHandler(IStoreRepository stores, IStoreCategoryRepository categories, IStoresUnitOfWork unitOfWork, IClock clock)
    : ICommandHandler<ChangeStoreCategoryCommand>
{
    public async Task<Result> HandleAsync(ChangeStoreCategoryCommand command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        var store = await stores.GetByIdAsync(new StoreId(command.StoreId), cancellationToken).ConfigureAwait(false);
        if (store is null)
        {
            return StoreErrors.StoreNotFound;
        }

        var category = await categories.GetByIdAsync(new StoreCategoryId(command.CategoryId), cancellationToken).ConfigureAwait(false);
        if (category is null)
        {
            return StoreErrors.CategoryNotFound.ForField("categoryId");
        }

        var changed = store.ChangeCategory(category, command.ActorId, clock.UtcNow);
        if (changed.IsFailure)
        {
            return changed;
        }

        await unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return Result.Success();
    }
}

internal sealed class ChangeStoreCurrencyHandler(IStoreRepository stores, IStoreListings listings, IStoresUnitOfWork unitOfWork, IClock clock)
    : ICommandHandler<ChangeStoreCurrencyCommand>
{
    public async Task<Result> HandleAsync(ChangeStoreCurrencyCommand command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        var store = await stores.GetByIdAsync(new StoreId(command.StoreId), cancellationToken).ConfigureAwait(false);
        if (store is null)
        {
            return StoreErrors.StoreNotFound;
        }

        var currency = Currency.FromCode(command.CurrencyCode);
        if (currency.IsFailure)
        {
            return currency.Error.ForField("currency");
        }

        var hasProducts = await listings.HasProductsAsync(store.Id.Value, cancellationToken).ConfigureAwait(false);
        var changed = store.ChangeCurrency(currency.Value, hasProducts, command.ActorId, clock.UtcNow);
        if (changed.IsFailure)
        {
            return changed;
        }

        await unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return Result.Success();
    }
}

internal sealed class SetStoreDirectContactHandler(IStoreRepository stores, IStoreCategoryRepository categories, IStoresUnitOfWork unitOfWork)
    : ICommandHandler<SetStoreDirectContactCommand>
{
    public async Task<Result> HandleAsync(SetStoreDirectContactCommand command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        var store = await stores.GetByIdAsync(new StoreId(command.StoreId), cancellationToken).ConfigureAwait(false);
        if (store is null)
        {
            return StoreErrors.StoreNotFound;
        }

        var category = await categories.GetByIdAsync(store.CategoryId, cancellationToken).ConfigureAwait(false);
        if (category is null)
        {
            return StoreErrors.CategoryNotFound;
        }

        DirectContact? contact = null;
        if (!string.IsNullOrWhiteSpace(command.Phone) || !string.IsNullOrWhiteSpace(command.Address))
        {
            var created = DirectContact.Create(command.Phone, command.Address);
            if (created.IsFailure)
            {
                return created.Error;
            }

            contact = created.Value;
        }

        var set = store.SetDirectContact(contact, category);
        if (set.IsFailure)
        {
            return set;
        }

        await unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return Result.Success();
    }
}

internal sealed class SetStoreLocationHandler(IStoreRepository stores, IStoresUnitOfWork unitOfWork)
    : StoreChangeHandler<SetStoreLocationCommand>(stores, unitOfWork)
{
    protected override Guid StoreIdOf(SetStoreLocationCommand command) => command.StoreId;

    protected override Result Change(Store store, SetStoreLocationCommand command)
    {
        var location = StoreLocations.From(command.Latitude, command.Longitude, command.Address);
        return location.IsFailure ? location : store.SetLocation(location.Value);
    }
}

internal sealed class SetStoreAddressVisibilityHandler(IStoreRepository stores, IStoresUnitOfWork unitOfWork, IClock clock)
    : StoreChangeHandler<SetStoreAddressVisibilityCommand>(stores, unitOfWork)
{
    protected override Guid StoreIdOf(SetStoreAddressVisibilityCommand command) => command.StoreId;

    protected override Result Change(Store store, SetStoreAddressVisibilityCommand command) =>
        store.SetAddressPublished(command.Published, command.ActorId, clock.UtcNow);
}

internal sealed class SetMyStoreLocationHandler(IStoreRepository stores, IStoresUnitOfWork unitOfWork) : ICommandHandler<SetMyStoreLocationCommand>
{
    public async Task<Result> HandleAsync(SetMyStoreLocationCommand command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        var store = await stores.GetByOwnerAsync(command.MerchantId, cancellationToken).ConfigureAwait(false);
        if (store is null)
        {
            return StoreErrors.StoreNotFound;
        }

        var location = StoreLocations.From(command.Latitude, command.Longitude, command.Address);
        var set = location.IsFailure ? location : store.SetLocation(location.Value);
        if (set.IsFailure)
        {
            return set;
        }

        await unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return Result.Success();
    }
}
