using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore;
using SouqSharm.SharedKernel.Abstractions;
using SouqSharm.SharedKernel.Domain;

namespace SouqSharm.SharedKernel.Infrastructure.Persistence;

/// <summary>
/// Generic base for aggregate repositories (from NexusCore's IGenericRepository idea, restricted to aggregate roots).
/// A module repository derives from it, overrides <see cref="QueryForLoad"/> to include the aggregate's children,
/// and adds the specific methods its interface declares. Nothing here exposes IQueryable to the application.
/// </summary>
public abstract class EfRepository<TContext, TAggregate, TId>(TContext context) : IRepository<TAggregate, TId>
    where TContext : DbContext
    where TAggregate : AggregateRoot<TId>
    where TId : notnull
{
    protected TContext Context { get; } = context;

    protected DbSet<TAggregate> Set => Context.Set<TAggregate>();

    /// <summary>The query used to load a whole aggregate. Override to Include child collections.</summary>
    protected virtual IQueryable<TAggregate> QueryForLoad => Set;

    public virtual Task<TAggregate?> GetByIdAsync(TId id, CancellationToken cancellationToken = default) =>
        QueryForLoad.FirstOrDefaultAsync(HasId(id), cancellationToken);

    public virtual void Add(TAggregate aggregate)
    {
        ArgumentNullException.ThrowIfNull(aggregate);
        Set.Add(aggregate);
    }

    public virtual void Remove(TAggregate aggregate)
    {
        ArgumentNullException.ThrowIfNull(aggregate);
        Set.Remove(aggregate);
    }

    /// <summary>entity => entity.Id == id, with id as a SQL parameter (works with strongly typed ids).</summary>
    protected static Expression<Func<TAggregate, bool>> HasId(TId id)
    {
        var entity = Expression.Parameter(typeof(TAggregate), "entity");
        Expression<Func<TId>> value = () => id;
        var body = Expression.Equal(Expression.Property(entity, nameof(Entity<TId>.Id)), value.Body);
        return Expression.Lambda<Func<TAggregate, bool>>(body, entity);
    }
}
