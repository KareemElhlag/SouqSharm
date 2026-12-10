using SouqSharm.Bookables.Application.Abstractions;
using SouqSharm.Bookables.Application.Common;
using SouqSharm.Bookables.Domain.Catalog;
using SouqSharm.Bookables.Domain.Details;
using SouqSharm.Bookables.Domain.Errors;
using SouqSharm.SharedKernel.Abstractions;
using SouqSharm.SharedKernel.Domain;
using SouqSharm.SharedKernel.Messaging;
using SouqSharm.SharedKernel.Paging;
using SouqSharm.SharedKernel.Primitives;
using SouqSharm.SharedKernel.Results;
using SouqSharm.SharedServices.Contracts.Storage;

namespace SouqSharm.Bookables.Application.Catalog;

internal sealed class ListPendingBookablesHandler(IBookableQueries queries) : IQueryHandler<ListPendingBookablesQuery, PagedList<BookableListItem>>
{
    public async Task<Result<PagedList<BookableListItem>>> HandleAsync(ListPendingBookablesQuery query, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);

        BookableKind? kind = null;
        if (!string.IsNullOrWhiteSpace(query.Kind))
        {
            var parsed = BookableInput.Kind(query.Kind);
            if (parsed.IsFailure)
            {
                return Result.Failure<PagedList<BookableListItem>>(parsed.Error);
            }

            kind = parsed.Value;
        }

        return await queries.ListPendingAsync(kind, new PageRequest(query.Page, query.PageSize), cancellationToken).ConfigureAwait(false);
    }
}

internal sealed class ListAllBookablesHandler(IBookableQueries queries) : IQueryHandler<ListAllBookablesQuery, PagedList<BookableListItem>>
{
    public async Task<Result<PagedList<BookableListItem>>> HandleAsync(ListAllBookablesQuery query, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);

        BookableKind? kind = null;
        if (!string.IsNullOrWhiteSpace(query.Kind))
        {
            var parsed = BookableInput.Kind(query.Kind);
            if (parsed.IsFailure)
            {
                return Result.Failure<PagedList<BookableListItem>>(parsed.Error);
            }

            kind = parsed.Value;
        }

        if (!string.IsNullOrWhiteSpace(query.State) && !string.Equals(query.State.Trim(), "Archived", StringComparison.OrdinalIgnoreCase)
            && ListFilters.ParseEnum<ApprovalState>(query.State, "state").IsFailure)
        {
            return ListFilters.Invalid("state");
        }

        return await queries.ListAllAsync(
            kind,
            query.State?.Trim(),
            query.StoreId,
            SearchText.Normalize(query.Search)?.ToLowerInvariant(),
            new PageRequest(query.Page, query.PageSize),
            cancellationToken).ConfigureAwait(false);
    }
}

internal sealed class GetBookableHandler(IBookableRepository bookables, IStoredObjects files) : IQueryHandler<GetBookableQuery, BookableResponse>
{
    public async Task<Result<BookableResponse>> HandleAsync(GetBookableQuery query, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        var bookable = await bookables.GetByIdAsync(new BookableId(query.BookableId), cancellationToken).ConfigureAwait(false);
        return bookable is null
            ? Result.Failure<BookableResponse>(BookableErrors.NotFound)
            : BookableViews.Full(bookable, files.ReadUrls(BookableFiles.Keys(bookable)));
    }
}

/// <summary>Team decision on a waiting item, guarded by the version the reviewer looked at.</summary>
internal abstract class BookableReviewHandler<TCommand>(IBookableRepository bookables, IBookablesUnitOfWork unitOfWork) : ICommandHandler<TCommand>
    where TCommand : ICommand
{
    public async Task<Result> HandleAsync(TCommand command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);

        var (bookableId, expectedVersion) = Target(command);
        var bookable = await bookables.GetByIdAsync(new BookableId(bookableId), cancellationToken).ConfigureAwait(false);
        if (bookable is null)
        {
            return BookableErrors.NotFound;
        }

        if (bookable.Version != expectedVersion)
        {
            return BookableErrors.StaleVersion;
        }

        var decided = Decide(bookable, command);
        if (decided.IsFailure)
        {
            return decided;
        }

        await unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return Result.Success();
    }

    protected abstract (Guid BookableId, uint ExpectedVersion) Target(TCommand command);

    protected abstract Result Decide(Bookable bookable, TCommand command);
}

internal sealed class ApproveBookableHandler(IBookableRepository bookables, IBookablesUnitOfWork unitOfWork, IClock clock, ISupportedLanguages languages)
    : BookableReviewHandler<ApproveBookableCommand>(bookables, unitOfWork)
{
    protected override (Guid BookableId, uint ExpectedVersion) Target(ApproveBookableCommand command) => (command.BookableId, command.ExpectedVersion);

    protected override Result Decide(Bookable bookable, ApproveBookableCommand command)
    {
        var final = BookableInput.Translations(bookable.Content.SourceLanguage, command.Names, command.Descriptions, command.Highlights, languages);
        if (final.IsFailure)
        {
            return final.Error;
        }

        BookableDetails? details = null;
        if (!string.IsNullOrWhiteSpace(command.DetailsJson))
        {
            var read = BookableInput.Details(bookable.Kind, command.DetailsJson, languages);
            if (read.IsFailure)
            {
                return read.Error;
            }

            details = read.Value;
        }

        return bookable.Approve(final.Value, details, languages.All, command.ActorId, clock.UtcNow);
    }
}

internal sealed class RejectBookableHandler(IBookableRepository bookables, IBookablesUnitOfWork unitOfWork, IClock clock)
    : BookableReviewHandler<RejectBookableCommand>(bookables, unitOfWork)
{
    protected override (Guid BookableId, uint ExpectedVersion) Target(RejectBookableCommand command) => (command.BookableId, command.ExpectedVersion);

    protected override Result Decide(Bookable bookable, RejectBookableCommand command) =>
        bookable.Reject(command.ActorId, command.Reason, clock.UtcNow);
}
