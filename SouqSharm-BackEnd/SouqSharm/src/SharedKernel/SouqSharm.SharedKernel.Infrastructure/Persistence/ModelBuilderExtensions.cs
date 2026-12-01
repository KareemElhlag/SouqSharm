using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore;
using SouqSharm.SharedKernel.Domain;

namespace SouqSharm.SharedKernel.Infrastructure.Persistence;

public static class ModelBuilderExtensions
{
    /// <summary>PostgreSQL system column that changes on every update of a row: the row version of every aggregate.</summary>
    public const string RowVersionColumn = "xmin";

    /// <summary>
    /// Maps <see cref="AggregateRoot{TId}.Version"/> of every aggregate root entity type to PostgreSQL's <c>xmin</c> as an
    /// optimistic-concurrency row version. Applied once by <see cref="ModuleDbContext"/>; modules write nothing for it.
    /// <c>xmin</c> is a system column, so no column is created by migrations. In an inheritance hierarchy (TPT/TPH) only the
    /// root table carries it: a change to a child-table column alone still updates the root row through the auditable
    /// columns (ModifiedAtUtc) — keep aggregates that use TPT auditable.
    /// </summary>
    public static ModelBuilder ApplyRowVersions(this ModelBuilder modelBuilder)
    {
        ArgumentNullException.ThrowIfNull(modelBuilder);

        var aggregates = modelBuilder.Model.GetEntityTypes()
            .Where(type => type.BaseType is null && !type.IsOwned() && IsAggregateRoot(type.ClrType))
            .ToList();

        foreach (var entityType in aggregates)
        {
            modelBuilder.Entity(entityType.ClrType)
                .Property(nameof(AggregateRoot<int>.Version))
                .HasColumnName(RowVersionColumn)
                .HasColumnType("xid")
                .IsRowVersion();
        }

        return modelBuilder;
    }

    /// <summary>True for any class deriving from <see cref="AggregateRoot{TId}"/>.</summary>
    public static bool IsAggregateRoot(Type type)
    {
        ArgumentNullException.ThrowIfNull(type);
        for (var current = type; current is not null; current = current.BaseType)
        {
            if (current.IsGenericType && current.GetGenericTypeDefinition() == typeof(AggregateRoot<>))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// Adds "WHERE IsDeleted = 0" to every root entity implementing <see cref="ISoftDeletable"/>.
    /// Call at the end of OnModelCreating. Use IgnoreQueryFilters() to read deleted rows (admin/audit).
    /// </summary>
    public static ModelBuilder ApplySoftDeleteQueryFilters(this ModelBuilder modelBuilder)
    {
        ArgumentNullException.ThrowIfNull(modelBuilder);

        var softDeletable = modelBuilder.Model.GetEntityTypes()
            .Where(type => type.BaseType is null && typeof(ISoftDeletable).IsAssignableFrom(type.ClrType))
            .ToList();

        foreach (var entityType in softDeletable)
        {
            var entity = Expression.Parameter(entityType.ClrType, "entity");
            var notDeleted = Expression.Not(Expression.Property(entity, nameof(ISoftDeletable.IsDeleted)));
            modelBuilder.Entity(entityType.ClrType).HasQueryFilter(Expression.Lambda(notDeleted, entity));
        }

        return modelBuilder;
    }
}
