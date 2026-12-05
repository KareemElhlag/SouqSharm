using SouqSharm.SharedKernel.Messaging;
using SouqSharm.SharedKernel.Primitives;
using SouqSharm.SharedKernel.Results;
using SouqSharm.Stores.Application.Abstractions;
using SouqSharm.Stores.Application.Stores;
using SouqSharm.Stores.Domain.Categories;
using SouqSharm.Stores.Domain.Errors;
using SouqSharm.Stores.Domain.Stores;

namespace SouqSharm.Stores.Application.Categories;

/// <summary>POST api/admin/store-categories. Names: iso code → text, every offered language optional but at least one.</summary>
public sealed record CreateStoreCategoryCommand(string Slug, IReadOnlyDictionary<string, string> Names, bool AllowsDirectContact, int DefaultCapabilities)
    : ICommand<Guid>;

/// <summary>PUT api/admin/store-categories/{id}. Existing stores keep their capabilities.</summary>
public sealed record UpdateStoreCategoryCommand(Guid CategoryId, IReadOnlyDictionary<string, string> Names, bool AllowsDirectContact, int DefaultCapabilities)
    : ICommand;

/// <summary>GET api/store-categories (public) and api/admin/store-categories.</summary>
public sealed record ListStoreCategoriesQuery : IQuery<IReadOnlyList<StoreCategoryResponse>>;

public sealed record StoreCategoryResponse(Guid Id, string Slug, IReadOnlyDictionary<string, string> Name, bool AllowsDirectContact, int DefaultCapabilities);

internal sealed class CreateStoreCategoryHandler(IStoreCategoryRepository categories, IStoresUnitOfWork unitOfWork, ISupportedLanguages languages)
    : ICommandHandler<CreateStoreCategoryCommand, Guid>
{
    public async Task<Result<Guid>> HandleAsync(CreateStoreCategoryCommand command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        var name = StoreTexts.Localized(command.Names, "names", languages);
        if (name.IsFailure)
        {
            return name.Error;
        }

        var category = StoreCategory.Create(command.Slug, name.Value, command.AllowsDirectContact, (StoreCapabilities)command.DefaultCapabilities);
        if (category.IsFailure)
        {
            return category.Error;
        }

        categories.Add(category.Value);
        await unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return category.Value.Id.Value;
    }
}

internal sealed class UpdateStoreCategoryHandler(IStoreCategoryRepository categories, IStoresUnitOfWork unitOfWork, ISupportedLanguages languages)
    : ICommandHandler<UpdateStoreCategoryCommand>
{
    public async Task<Result> HandleAsync(UpdateStoreCategoryCommand command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        var category = await categories.GetByIdAsync(new StoreCategoryId(command.CategoryId), cancellationToken).ConfigureAwait(false);
        if (category is null)
        {
            return StoreErrors.CategoryNotFound;
        }

        var name = StoreTexts.Localized(command.Names, "names", languages);
        if (name.IsFailure)
        {
            return name.Error;
        }

        var capabilities = category.SetDefaultCapabilities((StoreCapabilities)command.DefaultCapabilities);
        if (capabilities.IsFailure)
        {
            return capabilities.Error.ForField("defaultCapabilities");
        }

        category.Rename(name.Value);
        category.SetAllowsDirectContact(command.AllowsDirectContact);
        await unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return Result.Success();
    }
}

internal sealed class ListStoreCategoriesHandler(IStoreCategoryRepository categories) : IQueryHandler<ListStoreCategoriesQuery, IReadOnlyList<StoreCategoryResponse>>
{
    public async Task<Result<IReadOnlyList<StoreCategoryResponse>>> HandleAsync(ListStoreCategoriesQuery query, CancellationToken cancellationToken)
    {
        var all = await categories.ListAsync(cancellationToken).ConfigureAwait(false);
        IReadOnlyList<StoreCategoryResponse> list = all
            .OrderBy(c => c.Slug, StringComparer.Ordinal)
            .Select(c => new StoreCategoryResponse(c.Id.Value, c.Slug, StoreTexts.ToIso(c.Name)!, c.AllowsDirectContact, (int)c.DefaultCapabilities))
            .ToList();
        return Result.Success(list);
    }
}
