using SouqSharm.Listings.Application.Abstractions;
using SouqSharm.Listings.Application.Common;
using SouqSharm.Listings.Domain.Errors;
using SouqSharm.Listings.Domain.Products;
using SouqSharm.SharedKernel.Abstractions;
using SouqSharm.SharedKernel.Messaging;
using SouqSharm.SharedKernel.Primitives;
using SouqSharm.SharedKernel.Results;

namespace SouqSharm.Listings.Application.Products;

/// <summary>Team decision on a waiting product, guarded by the version the reviewer looked at.</summary>
internal abstract class ProductReviewHandler<TCommand>(IProductRepository products, IListingsUnitOfWork unitOfWork) : ICommandHandler<TCommand>
    where TCommand : ICommand
{
    public async Task<Result> HandleAsync(TCommand command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);

        var (productId, expectedVersion) = Target(command);

        // One transaction for the decision; the store owner's notice is the event consumer's job (ADR-0014).
        return await unitOfWork.ExecuteInTransactionAsync<Result>(
            async ct =>
            {
                var product = await products.GetByIdAsync(new ProductId(productId), ct).ConfigureAwait(false);
                if (product is null)
                {
                    return ListingErrors.ProductNotFound;
                }

                if (product.Version != expectedVersion)
                {
                    return ListingErrors.StaleVersion;
                }

                var decided = Decide(product, command);
                if (decided.IsFailure)
                {
                    return decided;
                }

                await unitOfWork.SaveChangesAsync(ct).ConfigureAwait(false);
                return Result.Success();
            },
            new TransactionOptions { RetryOnConflict = false },
            cancellationToken).ConfigureAwait(false);
    }

    protected abstract (Guid ProductId, uint ExpectedVersion) Target(TCommand command);

    protected abstract Result Decide(Product product, TCommand command);
}

internal sealed class ApproveProductHandler(
    IProductRepository products,
    IListingsUnitOfWork unitOfWork,
    IClock clock,
    ISupportedLanguages languages)
    : ProductReviewHandler<ApproveProductCommand>(products, unitOfWork)
{
    protected override (Guid ProductId, uint ExpectedVersion) Target(ApproveProductCommand command) => (command.ProductId, command.ExpectedVersion);

    protected override Result Decide(Product product, ApproveProductCommand command)
    {
        var final = ListingTexts.Translations(product.Content.SourceLanguage, command.Names, command.Descriptions, command.Features, languages);
        return final.IsFailure ? final.Error : product.Approve(final.Value, languages.All, command.ActorId, clock.UtcNow);
    }
}

internal sealed class RejectProductHandler(
    IProductRepository products,
    IListingsUnitOfWork unitOfWork,
    IClock clock)
    : ProductReviewHandler<RejectProductCommand>(products, unitOfWork)
{
    protected override (Guid ProductId, uint ExpectedVersion) Target(RejectProductCommand command) => (command.ProductId, command.ExpectedVersion);

    protected override Result Decide(Product product, RejectProductCommand command) =>
        product.Reject(command.ActorId, command.Reason, clock.UtcNow);
}
