using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using SouqSharm.Bookables.Application.Abstractions;
using SouqSharm.Bookables.Application.Bookings;
using SouqSharm.Bookables.Application.Catalog;
using SouqSharm.Bookables.Contracts;
using SouqSharm.Bookables.Domain.Errors;
using SouqSharm.Bookables.Infrastructure.Persistence;
using SouqSharm.Bookables.Infrastructure.Repositories;
using SouqSharm.Bookables.Infrastructure.Services;
using SouqSharm.Identity.Contracts;
using SouqSharm.SharedKernel.Infrastructure;
using SouqSharm.SharedKernel.Infrastructure.Messaging;
using SouqSharm.SharedKernel.Infrastructure.Persistence;
using SouqSharm.SharedKernel.Primitives;

namespace SouqSharm.Bookables.Infrastructure;

public static class BookablesInfrastructureExtensions
{
    /// <summary>
    /// Everything the Bookables module needs: DbContext (schema bookables), repositories, read queries, booking numbers,
    /// settings, the expiry job, handlers and the directory for other modules. Needs the Identity and Stores contracts,
    /// Storage (IStoredObjects) and the notification center (INotificationService).
    /// </summary>
    public static IServiceCollection AddBookablesModule(this IServiceCollection services, IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configuration);

        services.AddModuleDbContext<BookablesDbContext>(configuration, BookablesDbContext.SchemaName);
        services.AddScoped<IBookablesUnitOfWork>(sp => sp.GetRequiredService<BookablesDbContext>());
        services.AddUniqueConstraintError(BookablesConstraints.UniqueCategorySlug, BookableErrors.CategorySlugInvalid.ForField("slug"));

        services.AddScoped<IBookableRepository, BookableRepository>();
        services.AddScoped<IBookableCategoryRepository, BookableCategoryRepository>();
        services.AddScoped<IBookingRequestRepository, BookingRequestRepository>();
        services.AddScoped<IBookingNumberSequence, BookingNumberSequence>();
        services.AddScoped<IBookableQueries, BookableQueries>();
        services.AddScoped<IBookingQueries, BookingQueries>();
        services.AddScoped<IBookableStatistics, BookableStatistics>();
        services.AddScoped<IOpenRequestHolds, BookingHolds>();
        services.AddSingleton<IBookablesSettings, ConfigurationBookablesSettings>();
        services.TryAddSingleton<ISupportedLanguages>(SupportedLanguages.Default);
        services.TryAddSingleton<IPlatformTimeZone>(PlatformTimeZone.Default);
        services.AddScoped<IBookableDirectory, BookableDirectory>();
        services.AddHostedService<BookingExpiryJob>();
        services.AddHandlersFromAssembly(typeof(IBookablesUnitOfWork).Assembly);
        return services;
    }
}
