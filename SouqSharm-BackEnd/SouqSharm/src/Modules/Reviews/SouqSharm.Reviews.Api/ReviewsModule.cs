using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using SouqSharm.Api.Shared.Modules;
using SouqSharm.Api.Shared.Validation;
using SouqSharm.Reviews.Application.Reviews;
using SouqSharm.Reviews.Application.Validation;
using SouqSharm.Reviews.Infrastructure;

namespace SouqSharm.Reviews.Api;

/// <summary>Reviews of stores and products (rating 1–5 with an optional comment; no merchant reply, decision 5).</summary>
public sealed class ReviewsModule : IModule
{
    public string Name => "Reviews";

    public void AddServices(IServiceCollection services, IConfiguration configuration)
    {
        services.AddReviewsModule(configuration);
        services.AddMessageValidator<WriteMyReviewCommand, WriteMyReviewCommandValidator>();
        services.AddMessageValidator<WithdrawMyReviewCommand, WithdrawMyReviewCommandValidator>();
        services.AddMessageValidator<RemoveReviewCommand, RemoveReviewCommandValidator>();
        services.AddMessageValidator<ListReviewsQuery, ListReviewsQueryValidator>();
        services.AddMessageValidator<ListAllReviewsQuery, ListAllReviewsQueryValidator>();
    }
}
