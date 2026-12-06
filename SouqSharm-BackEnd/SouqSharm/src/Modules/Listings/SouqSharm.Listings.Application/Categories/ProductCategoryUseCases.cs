using SouqSharm.Listings.Application.Abstractions;
using SouqSharm.Listings.Application.Common;
using SouqSharm.Listings.Domain.Categories;
using SouqSharm.Listings.Domain.Errors;
using SouqSharm.Listings.Domain.Products;
using SouqSharm.SharedKernel.Abstractions;
using SouqSharm.SharedKernel.Messaging;
using SouqSharm.SharedKernel.Primitives;
using SouqSharm.SharedKernel.Results;

namespace SouqSharm.Listings.Application.Categories;

/// <summary>POST /api/admin/product-categories. Names: iso code → text.</summary>
public sealed record CreateProductCategoryCommand(string Slug, IReadOnlyDictionary<string, string> Names, Guid? ParentId) : ICommand<Guid>;

/// <summary>PUT /api/admin/product-categories/{id}.</summary>
public sealed record UpdateProductCategoryCommand(Guid CategoryId, IReadOnlyDictionary<string, string> Names, bool IsActive) : ICommand;

internal sealed class CreateProductCategoryHandler(IProductCategoryRepository categories, IListingsUnitOfWork unitOfWork, ISupportedLanguages languages, IClock clock)
    : ICommandHandler<CreateProductCategoryCommand, Guid>
{
    public async Task<Result<Guid>> HandleAsync(CreateProductCategoryCommand command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);

        ProductCategory? parent = null;
        if (command.ParentId is { } parentId)
        {
            parent = await categories.GetByIdAsync(new ProductCategoryId(parentId), cancellationToken).ConfigureAwait(false);
            if (parent is null)
            {
                return ListingErrors.CategoryNotFound.ForField("parentId");
            }
        }

        var names = ListingTexts.Localized(command.Names, "names", languages);
        if (names.IsFailure)
        {
            return names.Error;
        }

        var created = ProductCategory.Create(command.Slug, names.Value, parent, clock.UtcNow);
        if (created.IsFailure)
        {
            return created.Error.ForField("slug");
        }

        // A taken slug: the unique index answers (409).
        categories.Add(created.Value);
        await unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return created.Value.Id.Value;
    }
}

internal sealed class UpdateProductCategoryHandler(IProductCategoryRepository categories, IListingsUnitOfWork unitOfWork, ISupportedLanguages languages)
    : ICommandHandler<UpdateProductCategoryCommand>
{
    public async Task<Result> HandleAsync(UpdateProductCategoryCommand command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);

        var category = await categories.GetByIdAsync(new ProductCategoryId(command.CategoryId), cancellationToken).ConfigureAwait(false);
        if (category is null)
        {
            return ListingErrors.CategoryNotFound;
        }

        var names = ListingTexts.Localized(command.Names, "names", languages);
        if (names.IsFailure)
        {
            return names.Error;
        }

        category.Rename(names.Value);
        category.SetActive(command.IsActive);
        await unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return Result.Success();
    }
}
