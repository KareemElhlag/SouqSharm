using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using SouqSharm.Reviews.Application.Abstractions;
using SouqSharm.Reviews.Contracts;
using SouqSharm.Reviews.Infrastructure.Persistence;
using SouqSharm.Reviews.Infrastructure.Repositories;
using SouqSharm.SharedKernel.Infrastructure.Messaging;
using SouqSharm.SharedKernel.Infrastructure.Persistence;

namespace SouqSharm.Reviews.Infrastructure;

public static class ReviewsInfrastructureExtensions
{
    /// <summary>The Reviews module. Needs the Identity, Stores and Listings contracts.</summary>
    public static IServiceCollection AddReviewsModule(this IServiceCollection services, IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configuration);

        services.AddModuleDbContext<ReviewsDbContext>(configuration, ReviewsDbContext.SchemaName);
        services.AddScoped<IReviewsUnitOfWork>(sp => sp.GetRequiredService<ReviewsDbContext>());

        services.AddScoped<IReviewRepository, ReviewRepository>();
        services.AddScoped<IRatingSummaries, RatingSummaries>();
        services.AddScoped<IReviewQueries, ReviewQueries>();
        services.AddScoped<IReviewStatistics, ReviewStatistics>();
        services.AddHandlersFromAssembly(typeof(IReviewsUnitOfWork).Assembly);
        return services;
    }
}
