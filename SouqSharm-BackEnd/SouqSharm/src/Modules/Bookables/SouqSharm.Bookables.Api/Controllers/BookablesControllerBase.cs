using Microsoft.AspNetCore.Mvc;
using SouqSharm.Api.Shared.Controllers;
using SouqSharm.Api.Shared.Security;
using SouqSharm.SharedKernel.Messaging;
using SouqSharm.SharedKernel.Paging;

namespace SouqSharm.Bookables.Api.Controllers;

/// <summary>Shared helpers: who is calling, run a command, ask a query, page values from the query string.</summary>
public abstract class BookablesControllerBase : ApiControllerBase
{
    /// <summary>Route constraint for {kind}: activities, courses or services.</summary>
    public const string KindRoute = "{kind:regex(^(activities|courses|services)$)}";

    protected Guid Me => User.UserId();

    protected static int PageOf(int page) => Math.Max(page, 1);

    protected static int SizeOf(int pageSize) => pageSize <= 0 ? PageRequest.DefaultPageSize : pageSize;

    protected async Task<IActionResult> Run<TCommand>(ICommandHandler<TCommand> handler, TCommand command, CancellationToken cancellationToken)
        where TCommand : ICommand
    {
        ArgumentNullException.ThrowIfNull(handler);
        return FromResult(await handler.HandleAsync(command, cancellationToken).ConfigureAwait(false));
    }

    protected async Task<IActionResult> Ask<TQuery, TResult>(IQueryHandler<TQuery, TResult> handler, TQuery query, CancellationToken cancellationToken)
        where TQuery : IQuery<TResult>
    {
        ArgumentNullException.ThrowIfNull(handler);
        return FromResult(await handler.HandleAsync(query, cancellationToken).ConfigureAwait(false), value => Ok(value));
    }
}

public sealed record CreatedId(Guid Id);
