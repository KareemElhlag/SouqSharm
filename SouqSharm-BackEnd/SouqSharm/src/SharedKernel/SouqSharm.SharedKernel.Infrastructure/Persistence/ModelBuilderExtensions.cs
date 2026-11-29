using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore;
using SouqSharm.SharedKernel.Domain;

namespace SouqSharm.SharedKernel.Infrastructure.Persistence;

public static class ModelBuilderExtensions
{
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
