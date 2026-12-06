using SouqSharm.Bookables.Application.Abstractions;
using SouqSharm.Bookables.Application.Common;
using SouqSharm.Bookables.Domain.Catalog;
using SouqSharm.Bookables.Domain.Categories;
using SouqSharm.Bookables.Domain.Errors;
using SouqSharm.SharedKernel.Abstractions;
using SouqSharm.SharedKernel.Messaging;
using SouqSharm.SharedKernel.Primitives;
using SouqSharm.SharedKernel.Results;

namespace SouqSharm.Bookables.Application.Categories;

/// <summary>POST /api/admin/bookable-categories. Kind: activities, courses or services. Names: iso code → text.</summary>
public sealed record CreateBookableCategoryCommand(string Kind, string Slug, IReadOnlyDictionary<string, string> Names, Guid? ParentId) : ICommand<Guid>;

/// <summary>PUT /api/admin/bookable-categories/{id}.</summary>
public sealed record UpdateBookableCategoryCommand(Guid CategoryId, IReadOnlyDictionary<string, string> Names, bool IsActive) : ICommand;

/// <summary>GET api/{kind}/categories (active only) and api/admin/bookable-categories?kind= (all): the tree of one kind.</summary>
public sealed record ListBookableCategoriesQuery(string Kind, bool IncludeInactive) : IQuery<IReadOnlyList<BookableCategoryNode>>;

public sealed record BookableCategoryNode(Guid Id, string Kind, string Slug, IReadOnlyDictionary<string, string> Name, bool IsActive, IReadOnlyList<BookableCategoryNode> Children);

internal sealed class CreateBookableCategoryHandler(IBookableCategoryRepository categories, IBookablesUnitOfWork unitOfWork, ISupportedLanguages languages, IClock clock)
    : ICommandHandler<CreateBookableCategoryCommand, Guid>
{
    public async Task<Result<Guid>> HandleAsync(CreateBookableCategoryCommand command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);

        var kind = BookableInput.Kind(command.Kind);
        if (kind.IsFailure)
        {
            return kind.Error.ForField("kind");
        }

        BookableCategory? parent = null;
        if (command.ParentId is { } parentId)
        {
            parent = await categories.GetByIdAsync(new BookableCategoryId(parentId), cancellationToken).ConfigureAwait(false);
            if (parent is null)
            {
                return BookableErrors.CategoryNotFound.ForField("parentId");
            }
        }

        var names = BookableInput.Localized(command.Names, "names", languages);
        if (names.IsFailure)
        {
            return names.Error;
        }

        var created = BookableCategory.Create(kind.Value, command.Slug, names.Value, parent, clock.UtcNow);
        if (created.IsFailure)
        {
            return created.Error.ForField(created.Error.Code == BookablesErrorCodes.Category.SlugInvalid ? "slug" : "parentId");
        }

        // A taken slug: the unique index answers (409).
        categories.Add(created.Value);
        await unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return created.Value.Id.Value;
    }
}

internal sealed class UpdateBookableCategoryHandler(IBookableCategoryRepository categories, IBookablesUnitOfWork unitOfWork, ISupportedLanguages languages)
    : ICommandHandler<UpdateBookableCategoryCommand>
{
    public async Task<Result> HandleAsync(UpdateBookableCategoryCommand command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);

        var category = await categories.GetByIdAsync(new BookableCategoryId(command.CategoryId), cancellationToken).ConfigureAwait(false);
        if (category is null)
        {
            return BookableErrors.CategoryNotFound;
        }

        var names = BookableInput.Localized(command.Names, "names", languages);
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

internal sealed class ListBookableCategoriesHandler(IBookableCategoryRepository categories)
    : IQueryHandler<ListBookableCategoriesQuery, IReadOnlyList<BookableCategoryNode>>
{
    public async Task<Result<IReadOnlyList<BookableCategoryNode>>> HandleAsync(ListBookableCategoriesQuery query, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);

        var kind = BookableInput.Kind(query.Kind);
        if (kind.IsFailure)
        {
            return Result.Failure<IReadOnlyList<BookableCategoryNode>>(kind.Error);
        }

        var all = (await categories.ListAsync(kind.Value, cancellationToken).ConfigureAwait(false))
            .Where(c => query.IncludeInactive || c.IsActive)
            .ToList();

        // A sub-category whose parent is hidden is hidden too (it cannot be reached from the tree).
        IReadOnlyList<BookableCategoryNode> Children(BookableCategoryId? parent) => all
            .Where(c => c.ParentId == parent)
            .OrderBy(c => c.Slug, StringComparer.Ordinal)
            .Select(c => new BookableCategoryNode(c.Id.Value, BookableInput.Name(c.Kind), c.Slug, BookableInput.ToIso(c.Name)!, c.IsActive, Children(c.Id)))
            .ToList();

        return Result.Success(Children(null));
    }
}
