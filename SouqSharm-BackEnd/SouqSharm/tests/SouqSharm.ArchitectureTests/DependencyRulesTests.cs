using System.Reflection;
using SouqSharm.Api.Shared.Errors;
using SouqSharm.Identity.Api;
using SouqSharm.Identity.Application.Abstractions;
using SouqSharm.Identity.Domain.Users;
using SouqSharm.Identity.Infrastructure.Persistence;
using SouqSharm.SharedKernel.Infrastructure.Persistence;
using SouqSharm.SharedKernel.Results;
using SouqSharm.SharedServices.Contracts.Providers;
using SouqSharm.SharedServices.NotificationCenter.Api;
using SouqSharm.SharedServices.NotificationCenter.Application.Sending;
using SouqSharm.SharedServices.NotificationCenter.Domain.Outbox;
using SouqSharm.SharedServices.NotificationCenter.Infrastructure.Persistence;

namespace SouqSharm.ArchitectureTests;

/// <summary>
/// Enforces docs/ArchitectureDesigns/01-system-overview.md: which project may depend on which.
/// A failing test here means a piece of code is in the wrong project.
/// </summary>
public sealed class DependencyRulesTests
{
    private static readonly Assembly SharedKernel = typeof(Result).Assembly;
    private static readonly Assembly SharedKernelInfrastructure = typeof(AuditableInterceptor).Assembly;
    private static readonly Assembly SharedServicesContracts = typeof(IProvider).Assembly;
    private static readonly Assembly ApiShared = typeof(ErrorResponseFactory).Assembly;
    private static readonly Assembly IdentityDomain = typeof(User).Assembly;
    private static readonly Assembly IdentityApplication = typeof(IIdentityUnitOfWork).Assembly;
    private static readonly Assembly IdentityInfrastructure = typeof(AccountsDbContext).Assembly;
    private static readonly Assembly IdentityApi = typeof(IdentityModule).Assembly;
    private static readonly Assembly StoresDomain = typeof(SouqSharm.Stores.Domain.Stores.StoreId).Assembly;
    private static readonly Assembly IdentityContracts = typeof(SouqSharm.Identity.Contracts.IAccountDirectory).Assembly;
    private static readonly Assembly StoresContracts = typeof(SouqSharm.Stores.Contracts.IStoreDirectory).Assembly;
    private static readonly Assembly StoresApplication = typeof(SouqSharm.Stores.Application.Abstractions.IStoresUnitOfWork).Assembly;
    private static readonly Assembly ListingsDomain = typeof(SouqSharm.Listings.Domain.Products.Product).Assembly;
    private static readonly Assembly ListingsContracts = typeof(SouqSharm.Listings.Contracts.IListingCatalog).Assembly;
    private static readonly Assembly ListingsApplication = typeof(SouqSharm.Listings.Application.Abstractions.IListingsUnitOfWork).Assembly;
    private static readonly Assembly ReviewsDomain = typeof(SouqSharm.Reviews.Domain.Reviews.Review).Assembly;
    private static readonly Assembly ReviewsApplication = typeof(SouqSharm.Reviews.Application.Abstractions.IReviewsUnitOfWork).Assembly;
    private static readonly Assembly CommerceDomain = typeof(SouqSharm.Commerce.Domain.Carts.Cart).Assembly;
    private static readonly Assembly CommerceApplication = typeof(SouqSharm.Commerce.Application.Abstractions.ICommerceUnitOfWork).Assembly;
    private static readonly Assembly StoresInfrastructure = typeof(SouqSharm.Stores.Infrastructure.Persistence.StoresDbContext).Assembly;
    private static readonly Assembly ListingsInfrastructure = typeof(SouqSharm.Listings.Infrastructure.Persistence.ListingsDbContext).Assembly;
    private static readonly Assembly ReviewsInfrastructure = typeof(SouqSharm.Reviews.Infrastructure.Persistence.ReviewsDbContext).Assembly;
    private static readonly Assembly CommerceInfrastructure = typeof(SouqSharm.Commerce.Infrastructure.Persistence.CommerceDbContext).Assembly;
    private static readonly Assembly Notifications = typeof(SouqSharm.SharedServices.Notifications.NotificationsServiceCollectionExtensions).Assembly;
    private static readonly Assembly CenterDomain = typeof(OutboxMessage).Assembly;
    private static readonly Assembly CenterApplication = typeof(NotificationService).Assembly;
    private static readonly Assembly CenterInfrastructure = typeof(NotificationCenterDbContext).Assembly;
    private static readonly Assembly CenterApi = typeof(NotificationCenterModule).Assembly;
    private static readonly Assembly StorageApplication = typeof(SouqSharm.SharedServices.Storage.Application.StorageSettings).Assembly;
    private static readonly Assembly StorageInfrastructure = typeof(SouqSharm.SharedServices.Storage.Infrastructure.Persistence.StorageDbContext).Assembly;
    private static readonly Assembly StorageApi = typeof(SouqSharm.SharedServices.Storage.Api.StorageModule).Assembly;
    private static readonly Assembly StoresApi = typeof(SouqSharm.Stores.Api.StoresModule).Assembly;
    private static readonly Assembly ListingsApi = typeof(SouqSharm.Listings.Api.ListingsModule).Assembly;
    private static readonly Assembly ReviewsApi = typeof(SouqSharm.Reviews.Api.ReviewsModule).Assembly;
    private static readonly Assembly CommerceApi = typeof(SouqSharm.Commerce.Api.CommerceModule).Assembly;
    private static readonly Assembly BookablesDomain = typeof(SouqSharm.Bookables.Domain.Catalog.Bookable).Assembly;
    private static readonly Assembly BookablesContracts = typeof(SouqSharm.Bookables.Contracts.IBookableDirectory).Assembly;
    private static readonly Assembly BookablesApplication = typeof(SouqSharm.Bookables.Application.Abstractions.IBookablesUnitOfWork).Assembly;
    private static readonly Assembly BookablesInfrastructure = typeof(SouqSharm.Bookables.Infrastructure.Persistence.BookablesDbContext).Assembly;
    private static readonly Assembly BookablesApi = typeof(SouqSharm.Bookables.Api.BookablesModule).Assembly;

    private const string EfCore = "Microsoft.EntityFrameworkCore";
    private const string AspNetCore = "Microsoft.AspNetCore";
    private const string FluentValidation = "FluentValidation";
    private const string Npgsql = "Npgsql";

    public static TheoryData<string, string> ForbiddenDependencies() => new()
    {
        // SharedKernel: pure — BCL only, no other SouqSharm project.
        { SharedKernel.GetName().Name!, EfCore },
        { SharedKernel.GetName().Name!, Npgsql },
        { SharedKernel.GetName().Name!, AspNetCore },
        { SharedKernel.GetName().Name!, FluentValidation },
        { SharedKernel.GetName().Name!, "Microsoft.Extensions" },
        { SharedKernel.GetName().Name!, "SouqSharm.SharedKernel.Infrastructure" },
        { SharedKernel.GetName().Name!, "SouqSharm.SharedServices" },
        { SharedKernel.GetName().Name!, "SouqSharm.Api" },

        // SharedKernel.Infrastructure: EF Core yes, HTTP no.
        { SharedKernelInfrastructure.GetName().Name!, AspNetCore },
        { SharedKernelInfrastructure.GetName().Name!, FluentValidation },
        { SharedKernelInfrastructure.GetName().Name!, "SouqSharm.Api" },
        { SharedKernelInfrastructure.GetName().Name!, "SouqSharm.SharedServices" },

        // SharedServices.Contracts: contracts only.
        { SharedServicesContracts.GetName().Name!, EfCore },
        { SharedServicesContracts.GetName().Name!, Npgsql },
        { SharedServicesContracts.GetName().Name!, AspNetCore },
        { SharedServicesContracts.GetName().Name!, FluentValidation },
        { SharedServicesContracts.GetName().Name!, "SouqSharm.Api" },
        { SharedServicesContracts.GetName().Name!, "SouqSharm.SharedKernel.Infrastructure" },

        // Api.Shared: HTTP building blocks, no persistence, never the host.
        { ApiShared.GetName().Name!, EfCore },
        { ApiShared.GetName().Name!, Npgsql },
        { ApiShared.GetName().Name!, "SouqSharm.SharedKernel.Infrastructure" },
        { ApiShared.GetName().Name!, "SouqSharm.Api.dll" },

        // Module Domain (Identity): business rules only — SharedKernel and the BCL.
        { IdentityDomain.GetName().Name!, EfCore },
        { IdentityDomain.GetName().Name!, Npgsql },
        { IdentityDomain.GetName().Name!, AspNetCore },
        { IdentityDomain.GetName().Name!, FluentValidation },
        { IdentityDomain.GetName().Name!, "Microsoft.Extensions" },
        { IdentityDomain.GetName().Name!, "SouqSharm.SharedKernel.Infrastructure" },
        { IdentityDomain.GetName().Name!, "SouqSharm.SharedServices" },
        { IdentityDomain.GetName().Name!, "SouqSharm.Api" },
        { IdentityDomain.GetName().Name!, "SouqSharm.Identity.Application" },
        { IdentityDomain.GetName().Name!, "SouqSharm.Identity.Infrastructure" },

        // Module Domain (Stores): business rules only — SharedKernel and the BCL, no other module.
        { StoresDomain.GetName().Name!, EfCore },
        { StoresDomain.GetName().Name!, Npgsql },
        { StoresDomain.GetName().Name!, AspNetCore },
        { StoresDomain.GetName().Name!, FluentValidation },
        { StoresDomain.GetName().Name!, "Microsoft.Extensions" },
        { StoresDomain.GetName().Name!, "SouqSharm.SharedKernel.Infrastructure" },
        { StoresDomain.GetName().Name!, "SouqSharm.SharedServices" },
        { StoresDomain.GetName().Name!, "SouqSharm.Api" },
        { StoresDomain.GetName().Name!, "SouqSharm.Identity" },

        // Module Application (Identity): use cases + ports — no persistence or HTTP technology.
        { IdentityApplication.GetName().Name!, EfCore },
        { IdentityApplication.GetName().Name!, Npgsql },
        { IdentityApplication.GetName().Name!, AspNetCore },
        { IdentityApplication.GetName().Name!, "SouqSharm.SharedKernel.Infrastructure" },
        { IdentityApplication.GetName().Name!, "SouqSharm.Identity.Infrastructure" },
        { IdentityApplication.GetName().Name!, "SouqSharm.Api" },

        // Module Infrastructure (Identity): persistence, never HTTP.
        { IdentityInfrastructure.GetName().Name!, AspNetCore },
        { IdentityInfrastructure.GetName().Name!, FluentValidation },
        { IdentityInfrastructure.GetName().Name!, "SouqSharm.Api" },
        { IdentityInfrastructure.GetName().Name!, "SouqSharm.Identity.Api" },

        // Module Api (Identity): HTTP only — talks to handlers, never to EF Core or the database directly.
        { IdentityApi.GetName().Name!, EfCore },
        { IdentityApi.GetName().Name!, Npgsql },
        { IdentityApi.GetName().Name!, "SouqSharm.Api.dll" },

        // SharedServices implementations: providers only — no module, no persistence.
        { Notifications.GetName().Name!, EfCore },
        { Notifications.GetName().Name!, Npgsql },
        { Notifications.GetName().Name!, "SouqSharm.Identity" },
        { Notifications.GetName().Name!, "SouqSharm.Api" },
        { Notifications.GetName().Name!, "SouqSharm.SharedKernel.Infrastructure" },

        // Identity.Application talks to notifications through the contract only.
        { IdentityApplication.GetName().Name!, "SouqSharm.SharedServices.Notifications" },
        { IdentityApplication.GetName().Name!, "SouqSharm.SharedServices.NotificationCenter" },
        { IdentityInfrastructure.GetName().Name!, "SouqSharm.SharedServices.NotificationCenter" },

        // NotificationCenter (shared engine): layered like a module, and never depends on a business module.
        { CenterDomain.GetName().Name!, EfCore },
        { CenterDomain.GetName().Name!, AspNetCore },
        { CenterDomain.GetName().Name!, "SouqSharm.SharedServices" },
        { CenterDomain.GetName().Name!, "SouqSharm.Identity" },
        { CenterApplication.GetName().Name!, EfCore },
        { CenterApplication.GetName().Name!, Npgsql },
        { CenterApplication.GetName().Name!, AspNetCore },
        { CenterApplication.GetName().Name!, "SouqSharm.SharedServices.NotificationCenter.Infrastructure" },
        { CenterApplication.GetName().Name!, "SouqSharm.Identity" },
        { CenterInfrastructure.GetName().Name!, AspNetCore },
        { CenterInfrastructure.GetName().Name!, "SouqSharm.Api" },
        { CenterInfrastructure.GetName().Name!, "SouqSharm.Identity" },
        { CenterApi.GetName().Name!, Npgsql },
        { CenterApi.GetName().Name!, "SouqSharm.Identity" },

        // Module Contracts (Identity): what other modules may ask — SharedKernel only.
        { IdentityContracts.GetName().Name!, EfCore },
        { IdentityContracts.GetName().Name!, AspNetCore },
        { IdentityContracts.GetName().Name!, "SouqSharm.Identity.Domain" },
        { IdentityContracts.GetName().Name!, "SouqSharm.Identity.Application" },
        { IdentityContracts.GetName().Name!, "SouqSharm.Identity.Infrastructure" },
        { IdentityContracts.GetName().Name!, "SouqSharm.SharedKernel.Infrastructure" },

        // Module Contracts (Stores): SharedKernel only.
        { StoresContracts.GetName().Name!, EfCore },
        { StoresContracts.GetName().Name!, AspNetCore },
        { StoresContracts.GetName().Name!, "SouqSharm.Stores.Domain" },
        { StoresContracts.GetName().Name!, "SouqSharm.Stores.Application" },
        { StoresContracts.GetName().Name!, "SouqSharm.Identity" },
        { StoresContracts.GetName().Name!, "SouqSharm.SharedKernel.Infrastructure" },

        // Module Application (Stores): use cases + ports; other modules only through their Contracts.
        { StoresApplication.GetName().Name!, EfCore },
        { StoresApplication.GetName().Name!, Npgsql },
        { StoresApplication.GetName().Name!, AspNetCore },
        { StoresApplication.GetName().Name!, "SouqSharm.SharedKernel.Infrastructure" },
        { StoresApplication.GetName().Name!, "SouqSharm.Api" },
        { StoresApplication.GetName().Name!, "SouqSharm.Identity.Domain" },
        { StoresApplication.GetName().Name!, "SouqSharm.Identity.Application" },
        { StoresApplication.GetName().Name!, "SouqSharm.Identity.Infrastructure" },

        // Module Domain (Listings): business rules only.
        { ListingsDomain.GetName().Name!, EfCore },
        { ListingsDomain.GetName().Name!, Npgsql },
        { ListingsDomain.GetName().Name!, AspNetCore },
        { ListingsDomain.GetName().Name!, FluentValidation },
        { ListingsDomain.GetName().Name!, "Microsoft.Extensions" },
        { ListingsDomain.GetName().Name!, "SouqSharm.SharedKernel.Infrastructure" },
        { ListingsDomain.GetName().Name!, "SouqSharm.SharedServices" },
        { ListingsDomain.GetName().Name!, "SouqSharm.Api" },
        { ListingsDomain.GetName().Name!, "SouqSharm.Identity" },
        { ListingsDomain.GetName().Name!, "SouqSharm.Stores" },

        // Module Contracts (Listings): SharedKernel only.
        { ListingsContracts.GetName().Name!, EfCore },
        { ListingsContracts.GetName().Name!, AspNetCore },
        { ListingsContracts.GetName().Name!, "SouqSharm.Listings.Domain" },
        { ListingsContracts.GetName().Name!, "SouqSharm.Listings.Application" },
        { ListingsContracts.GetName().Name!, "SouqSharm.Stores" },
        { ListingsContracts.GetName().Name!, "SouqSharm.Identity" },
        { ListingsContracts.GetName().Name!, "SouqSharm.SharedKernel.Infrastructure" },

        // Module Application (Listings): other modules only through their Contracts.
        { ListingsApplication.GetName().Name!, EfCore },
        { ListingsApplication.GetName().Name!, Npgsql },
        { ListingsApplication.GetName().Name!, AspNetCore },
        { ListingsApplication.GetName().Name!, "SouqSharm.SharedKernel.Infrastructure" },
        { ListingsApplication.GetName().Name!, "SouqSharm.Api" },
        { ListingsApplication.GetName().Name!, "SouqSharm.Identity" },
        { ListingsApplication.GetName().Name!, "SouqSharm.Stores.Domain" },
        { ListingsApplication.GetName().Name!, "SouqSharm.Stores.Application" },

        // Module Domain (Reviews): business rules only.
        { ReviewsDomain.GetName().Name!, EfCore },
        { ReviewsDomain.GetName().Name!, Npgsql },
        { ReviewsDomain.GetName().Name!, AspNetCore },
        { ReviewsDomain.GetName().Name!, FluentValidation },
        { ReviewsDomain.GetName().Name!, "Microsoft.Extensions" },
        { ReviewsDomain.GetName().Name!, "SouqSharm.SharedKernel.Infrastructure" },
        { ReviewsDomain.GetName().Name!, "SouqSharm.SharedServices" },
        { ReviewsDomain.GetName().Name!, "SouqSharm.Api" },
        { ReviewsDomain.GetName().Name!, "SouqSharm.Identity" },
        { ReviewsDomain.GetName().Name!, "SouqSharm.Stores" },
        { ReviewsDomain.GetName().Name!, "SouqSharm.Listings" },

        // Module Application (Reviews): other modules only through their Contracts.
        { ReviewsApplication.GetName().Name!, EfCore },
        { ReviewsApplication.GetName().Name!, Npgsql },
        { ReviewsApplication.GetName().Name!, AspNetCore },
        { ReviewsApplication.GetName().Name!, "SouqSharm.SharedKernel.Infrastructure" },
        { ReviewsApplication.GetName().Name!, "SouqSharm.Api" },
        { ReviewsApplication.GetName().Name!, "SouqSharm.Identity.Domain" },
        { ReviewsApplication.GetName().Name!, "SouqSharm.Identity.Application" },
        { ReviewsApplication.GetName().Name!, "SouqSharm.Stores.Domain" },
        { ReviewsApplication.GetName().Name!, "SouqSharm.Stores.Application" },
        { ReviewsApplication.GetName().Name!, "SouqSharm.Listings.Domain" },
        { ReviewsApplication.GetName().Name!, "SouqSharm.Listings.Application" },
        { ReviewsApplication.GetName().Name!, "SouqSharm.Bookables.Domain" },
        { ReviewsApplication.GetName().Name!, "SouqSharm.Bookables.Application" },

        // Module Domain (Bookables): business rules only.
        { BookablesDomain.GetName().Name!, EfCore },
        { BookablesDomain.GetName().Name!, Npgsql },
        { BookablesDomain.GetName().Name!, AspNetCore },
        { BookablesDomain.GetName().Name!, FluentValidation },
        { BookablesDomain.GetName().Name!, "Microsoft.Extensions" },
        { BookablesDomain.GetName().Name!, "SouqSharm.SharedKernel.Infrastructure" },
        { BookablesDomain.GetName().Name!, "SouqSharm.SharedServices" },
        { BookablesDomain.GetName().Name!, "SouqSharm.Api" },
        { BookablesDomain.GetName().Name!, "SouqSharm.Identity" },
        { BookablesDomain.GetName().Name!, "SouqSharm.Stores" },
        { BookablesDomain.GetName().Name!, "SouqSharm.Listings" },
        { BookablesDomain.GetName().Name!, "SouqSharm.Commerce" },

        // Module Contracts (Bookables): SharedKernel only.
        { BookablesContracts.GetName().Name!, EfCore },
        { BookablesContracts.GetName().Name!, AspNetCore },
        { BookablesContracts.GetName().Name!, "SouqSharm.Bookables.Domain" },
        { BookablesContracts.GetName().Name!, "SouqSharm.Bookables.Application" },
        { BookablesContracts.GetName().Name!, "SouqSharm.Stores" },
        { BookablesContracts.GetName().Name!, "SouqSharm.Identity" },
        { BookablesContracts.GetName().Name!, "SouqSharm.SharedKernel.Infrastructure" },

        // Module Application (Bookables): other modules only through their Contracts.
        { BookablesApplication.GetName().Name!, EfCore },
        { BookablesApplication.GetName().Name!, Npgsql },
        { BookablesApplication.GetName().Name!, AspNetCore },
        { BookablesApplication.GetName().Name!, "SouqSharm.SharedKernel.Infrastructure" },
        { BookablesApplication.GetName().Name!, "SouqSharm.Api" },
        { BookablesApplication.GetName().Name!, "SouqSharm.Identity.Domain" },
        { BookablesApplication.GetName().Name!, "SouqSharm.Identity.Application" },
        { BookablesApplication.GetName().Name!, "SouqSharm.Stores.Domain" },
        { BookablesApplication.GetName().Name!, "SouqSharm.Stores.Application" },
        { BookablesApplication.GetName().Name!, "SouqSharm.Listings" },
        { BookablesApplication.GetName().Name!, "SouqSharm.Commerce" },
        { BookablesApplication.GetName().Name!, "SouqSharm.Reviews" },

        // Module Domain (Commerce): business rules only.
        { CommerceDomain.GetName().Name!, EfCore },
        { CommerceDomain.GetName().Name!, Npgsql },
        { CommerceDomain.GetName().Name!, AspNetCore },
        { CommerceDomain.GetName().Name!, FluentValidation },
        { CommerceDomain.GetName().Name!, "Microsoft.Extensions" },
        { CommerceDomain.GetName().Name!, "SouqSharm.SharedKernel.Infrastructure" },
        { CommerceDomain.GetName().Name!, "SouqSharm.SharedServices" },
        { CommerceDomain.GetName().Name!, "SouqSharm.Api" },
        { CommerceDomain.GetName().Name!, "SouqSharm.Identity" },
        { CommerceDomain.GetName().Name!, "SouqSharm.Stores" },
        { CommerceDomain.GetName().Name!, "SouqSharm.Listings" },

        // Module Application (Commerce): other modules only through their Contracts.
        { CommerceApplication.GetName().Name!, EfCore },
        { CommerceApplication.GetName().Name!, Npgsql },
        { CommerceApplication.GetName().Name!, AspNetCore },
        { CommerceApplication.GetName().Name!, "SouqSharm.SharedKernel.Infrastructure" },
        { CommerceApplication.GetName().Name!, "SouqSharm.Api" },
        { CommerceApplication.GetName().Name!, "SouqSharm.Identity.Domain" },
        { CommerceApplication.GetName().Name!, "SouqSharm.Identity.Application" },
        { CommerceApplication.GetName().Name!, "SouqSharm.Stores.Domain" },
        { CommerceApplication.GetName().Name!, "SouqSharm.Stores.Application" },
        { CommerceApplication.GetName().Name!, "SouqSharm.Listings.Domain" },
        { CommerceApplication.GetName().Name!, "SouqSharm.Listings.Application" },

        // Module Infrastructure (Stores): persistence, never HTTP or another module's persistence.
        { StoresInfrastructure.GetName().Name!, AspNetCore },
        { StoresInfrastructure.GetName().Name!, "SouqSharm.Api" },
        { StoresInfrastructure.GetName().Name!, "SouqSharm.Identity.Infrastructure" },
        { StoresInfrastructure.GetName().Name!, "SouqSharm.Identity.Domain" },
        { StoresInfrastructure.GetName().Name!, "SouqSharm.Listings" },

        // Module Infrastructure (Listings).
        { ListingsInfrastructure.GetName().Name!, AspNetCore },
        { ListingsInfrastructure.GetName().Name!, "SouqSharm.Api" },
        { ListingsInfrastructure.GetName().Name!, "SouqSharm.Identity" },
        { ListingsInfrastructure.GetName().Name!, "SouqSharm.Stores.Infrastructure" },
        { ListingsInfrastructure.GetName().Name!, "SouqSharm.Stores.Domain" },
        { ListingsInfrastructure.GetName().Name!, "SouqSharm.Stores.Application" },

        // Module Infrastructure (Reviews).
        { ReviewsInfrastructure.GetName().Name!, AspNetCore },
        { ReviewsInfrastructure.GetName().Name!, "SouqSharm.Api" },
        { ReviewsInfrastructure.GetName().Name!, "SouqSharm.Identity.Infrastructure" },
        { ReviewsInfrastructure.GetName().Name!, "SouqSharm.Stores.Infrastructure" },
        { ReviewsInfrastructure.GetName().Name!, "SouqSharm.Listings.Infrastructure" },

        // Module Infrastructure (Commerce).
        { CommerceInfrastructure.GetName().Name!, AspNetCore },
        { CommerceInfrastructure.GetName().Name!, "SouqSharm.Api" },
        { CommerceInfrastructure.GetName().Name!, "SouqSharm.Identity.Infrastructure" },
        { CommerceInfrastructure.GetName().Name!, "SouqSharm.Stores.Infrastructure" },
        { CommerceInfrastructure.GetName().Name!, "SouqSharm.Listings.Infrastructure" },

        // Module Infrastructure (Bookables).
        { BookablesInfrastructure.GetName().Name!, AspNetCore },
        { BookablesInfrastructure.GetName().Name!, "SouqSharm.Api" },
        { BookablesInfrastructure.GetName().Name!, "SouqSharm.Identity.Infrastructure" },
        { BookablesInfrastructure.GetName().Name!, "SouqSharm.Stores.Infrastructure" },
        { BookablesInfrastructure.GetName().Name!, "SouqSharm.Listings" },
        { BookablesInfrastructure.GetName().Name!, "SouqSharm.Commerce" },

        // Object storage: a shared service, never a business module; use cases without EF Core or HTTP.
        { StorageApplication.GetName().Name!, EfCore },
        { StorageApplication.GetName().Name!, Npgsql },
        { StorageApplication.GetName().Name!, AspNetCore },
        { StorageApplication.GetName().Name!, "SouqSharm.SharedKernel.Infrastructure" },
        { StorageApplication.GetName().Name!, "SouqSharm.Api" },
        { StorageApplication.GetName().Name!, "SouqSharm.Identity" },
        { StorageApplication.GetName().Name!, "SouqSharm.Stores" },
        { StorageApplication.GetName().Name!, "SouqSharm.Listings" },
        { StorageInfrastructure.GetName().Name!, AspNetCore },
        { StorageInfrastructure.GetName().Name!, "SouqSharm.Api" },
        { StorageInfrastructure.GetName().Name!, "SouqSharm.Identity" },
        { StorageInfrastructure.GetName().Name!, "SouqSharm.Stores" },
        { StorageInfrastructure.GetName().Name!, "SouqSharm.Listings" },

        // Module Api projects: HTTP only — handlers, never EF Core, the database or another module's Api.
        { StorageApi.GetName().Name!, EfCore },
        { StorageApi.GetName().Name!, Npgsql },
        { StorageApi.GetName().Name!, "SouqSharm.Api.dll" },
        { StoresApi.GetName().Name!, EfCore },
        { StoresApi.GetName().Name!, Npgsql },
        { StoresApi.GetName().Name!, "SouqSharm.Api.dll" },
        { StoresApi.GetName().Name!, "SouqSharm.Listings" },
        { StoresApi.GetName().Name!, "SouqSharm.Identity.Api" },
        { ListingsApi.GetName().Name!, EfCore },
        { ListingsApi.GetName().Name!, Npgsql },
        { ListingsApi.GetName().Name!, "SouqSharm.Api.dll" },
        { ListingsApi.GetName().Name!, "SouqSharm.Stores.Api" },
        { ListingsApi.GetName().Name!, "SouqSharm.Identity.Api" },
        { ReviewsApi.GetName().Name!, EfCore },
        { ReviewsApi.GetName().Name!, Npgsql },
        { ReviewsApi.GetName().Name!, "SouqSharm.Api.dll" },
        { ReviewsApi.GetName().Name!, "SouqSharm.Identity.Api" },
        { CommerceApi.GetName().Name!, EfCore },
        { CommerceApi.GetName().Name!, Npgsql },
        { CommerceApi.GetName().Name!, "SouqSharm.Api.dll" },
        { CommerceApi.GetName().Name!, "SouqSharm.Identity.Api" },
        { CommerceApi.GetName().Name!, "SouqSharm.Stores.Api" },
        { CommerceApi.GetName().Name!, "SouqSharm.Listings.Api" },
        { BookablesApi.GetName().Name!, EfCore },
        { BookablesApi.GetName().Name!, Npgsql },
        { BookablesApi.GetName().Name!, "SouqSharm.Api.dll" },
        { BookablesApi.GetName().Name!, "SouqSharm.Identity.Api" },
        { BookablesApi.GetName().Name!, "SouqSharm.Stores.Api" },
        { BookablesApi.GetName().Name!, "SouqSharm.Listings.Api" },
        { BookablesApi.GetName().Name!, "SouqSharm.Commerce.Api" },
    };

    [Theory]
    [MemberData(nameof(ForbiddenDependencies))]
    public void Project_DoesNotDependOn(string project, string forbiddenPrefix)
    {
        var assembly = AllProjects().Single(a => a.GetName().Name == project);

        var violations = assembly.GetReferencedAssemblies()
            .Select(reference => reference.Name ?? string.Empty)
            .Where(name => forbiddenPrefix.EndsWith(".dll", StringComparison.Ordinal)
                ? name == forbiddenPrefix[..^4]
                : name.StartsWith(forbiddenPrefix, StringComparison.Ordinal));

        Assert.Empty(violations);
    }

    [Fact]
    public void EveryType_LivesInItsProjectNamespace()
    {
        var violations = AllProjects()
            .SelectMany(assembly => assembly.GetTypes()
                .Where(type => type.Namespace is not null
                    && !type.Name.StartsWith('<')
                    && !type.Namespace.StartsWith(assembly.GetName().Name!, StringComparison.Ordinal)
                    && !IsCompilerGenerated(type))
                .Select(type => $"{assembly.GetName().Name}: {type.FullName}"));

        Assert.Empty(violations);
    }

    [Fact]
    public void SharedKernelErrors_AreImmutableRecords()
    {
        Assert.True(typeof(Error).GetProperties().All(p => p.SetMethod is null || p.SetMethod.IsPrivate
            || p.SetMethod.ReturnParameter.GetRequiredCustomModifiers().Any(m => m.Name == "IsExternalInit")));
    }

    private static Assembly[] AllProjects() =>
        [SharedKernel, SharedKernelInfrastructure, SharedServicesContracts, ApiShared, IdentityDomain, IdentityApplication, IdentityInfrastructure, IdentityApi, StoresDomain, Notifications, CenterDomain, CenterApplication, CenterInfrastructure, CenterApi, IdentityContracts, StoresContracts, StoresApplication, ListingsDomain, ListingsContracts, ListingsApplication, ReviewsDomain, ReviewsApplication, CommerceDomain, CommerceApplication, StoresInfrastructure, ListingsInfrastructure, ReviewsInfrastructure, CommerceInfrastructure, StorageApplication, StorageInfrastructure, StorageApi, StoresApi, ListingsApi, ReviewsApi, CommerceApi, BookablesDomain, BookablesContracts, BookablesApplication, BookablesInfrastructure, BookablesApi, typeof(Program).Assembly];

    private static bool IsCompilerGenerated(Type type) =>
        type.GetCustomAttributes(typeof(System.Runtime.CompilerServices.CompilerGeneratedAttribute), false).Length > 0
        || type.Namespace!.StartsWith("Microsoft.", StringComparison.Ordinal)
        || type.Namespace.StartsWith("System.", StringComparison.Ordinal);
}
