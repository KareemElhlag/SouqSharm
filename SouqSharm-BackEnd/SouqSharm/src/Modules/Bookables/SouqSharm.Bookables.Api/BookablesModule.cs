using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using SouqSharm.Api.Shared.Modules;
using SouqSharm.Api.Shared.Validation;
using SouqSharm.Bookables.Application.Bookings;
using SouqSharm.Bookables.Application.Catalog;
using SouqSharm.Bookables.Application.Categories;
using SouqSharm.Bookables.Application.Validation;
using SouqSharm.Bookables.Infrastructure;

namespace SouqSharm.Bookables.Api;

/// <summary>
/// Bookables: activities, courses and services with team approval, their categories, the public catalog and booking
/// requests followed by the team on WhatsApp. Needs Identity, Stores, Storage and the notification center.
/// Settings: "Bookables" section. Details: docs/build/20-bookables.md.
/// </summary>
public sealed class BookablesModule : IModule
{
    public string Name => "Bookables";

    public void AddServices(IServiceCollection services, IConfiguration configuration)
    {
        services.AddBookablesModule(configuration);
        services.AddMessageValidator<RequestBookingCommand, RequestBookingCommandValidator>();
        services.AddMessageValidator<CancelMyBookingCommand, CancelMyBookingCommandValidator>();
        services.AddMessageValidator<ChangeBookingStatusCommand, ChangeBookingStatusCommandValidator>();
        services.AddMessageValidator<CreateBookableCommand, CreateBookableCommandValidator>();
        services.AddMessageValidator<UpdateBookableCommand, UpdateBookableCommandValidator>();
        services.AddMessageValidator<ChangeBookableDetailsCommand, ChangeBookableDetailsCommandValidator>();
        services.AddMessageValidator<AddBookableMediaCommand, AddBookableMediaCommandValidator>();
        services.AddMessageValidator<RemoveBookableMediaCommand, RemoveBookableMediaCommandValidator>();
        services.AddMessageValidator<ArchiveBookableCommand, ArchiveBookableCommandValidator>();
        services.AddMessageValidator<UnarchiveBookableCommand, UnarchiveBookableCommandValidator>();
        services.AddMessageValidator<GetMyBookableQuery, GetMyBookableQueryValidator>();
        services.AddMessageValidator<ListMyBookablesQuery, ListMyBookablesQueryValidator>();
        services.AddMessageValidator<ListPendingBookablesQuery, ListPendingBookablesQueryValidator>();
        services.AddMessageValidator<ListAllBookablesQuery, ListAllBookablesQueryValidator>();
        services.AddMessageValidator<ApproveBookableCommand, ApproveBookableCommandValidator>();
        services.AddMessageValidator<RejectBookableCommand, RejectBookableCommandValidator>();
        services.AddMessageValidator<BrowseBookablesQuery, BrowseBookablesQueryValidator>();
        services.AddMessageValidator<GetPublicBookableQuery, GetPublicBookableQueryValidator>();
        services.AddMessageValidator<CreateBookableCategoryCommand, CreateBookableCategoryCommandValidator>();
        services.AddMessageValidator<UpdateBookableCategoryCommand, UpdateBookableCategoryCommandValidator>();
        services.AddMessageValidator<ListBookableCategoriesQuery, ListBookableCategoriesQueryValidator>();
    }
}
