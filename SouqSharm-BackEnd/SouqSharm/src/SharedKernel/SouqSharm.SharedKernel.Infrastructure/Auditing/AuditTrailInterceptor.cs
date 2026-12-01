using System.Reflection;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Diagnostics;
using SouqSharm.SharedKernel.Abstractions;
using SouqSharm.SharedKernel.Domain;
using SouqSharm.SharedKernel.Primitives;

namespace SouqSharm.SharedKernel.Infrastructure.Auditing;

/// <summary>
/// For every entity marked <see cref="AuditedAttribute"/>: adds an audit row (created/updated/deleted, old → new
/// values, secrets masked) to the same SaveChanges, so the change and its audit row commit or roll back together.
/// Runs after soft delete and the auditable columns (a soft delete is recorded as an update of is_deleted).
/// </summary>
public sealed class AuditTrailInterceptor(IClock clock, IServiceProvider services) : SaveChangesInterceptor
{
    /// <summary>Technical columns that only add noise to the trail.</summary>
    private static readonly HashSet<string> Ignored = new(StringComparer.Ordinal)
    {
        nameof(AggregateRoot<int>.Version), nameof(IAuditable.ModifiedAtUtc), nameof(IAuditable.ModifiedBy),
    };

    public override InterceptionResult<int> SavingChanges(DbContextEventData eventData, InterceptionResult<int> result)
    {
        ArgumentNullException.ThrowIfNull(eventData);
        Record(eventData.Context);
        return base.SavingChanges(eventData, result);
    }

    public override ValueTask<InterceptionResult<int>> SavingChangesAsync(
        DbContextEventData eventData,
        InterceptionResult<int> result,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(eventData);
        Record(eventData.Context);
        return base.SavingChangesAsync(eventData, result, cancellationToken);
    }

    private void Record(DbContext? context)
    {
        if (context?.Model.FindEntityType(typeof(AuditEntry)) is null)
        {
            return;
        }

        var now = clock.UtcNow;
        var rows = new List<AuditEntry>();
        foreach (var entry in context.ChangeTracker.Entries())
        {
            if (entry.Entity is AuditEntry
                || entry.State is not (EntityState.Added or EntityState.Modified or EntityState.Deleted)
                || entry.Entity.GetType().GetCustomAttribute<AuditedAttribute>(inherit: true) is null)
            {
                continue;
            }

            var changes = Changes(entry);
            if (entry.State == EntityState.Modified && changes.Count == 0)
            {
                continue;
            }

            var type = entry.Metadata.ClrType.Name;
            var verb = entry.State switch { EntityState.Added => "created", EntityState.Deleted => "deleted", _ => "updated" };
            var key = string.Join(",", entry.Metadata.FindPrimaryKey()!.Properties.Select(p => AuditValues.Text(Provider(entry.Property(p.Name)))));
            rows.Add(AuditValues.Entry(services, now, $"{type.ToLowerInvariant()}.{verb}", type, key, JsonSerializer.Serialize(changes)));
        }

        context.AddRange(rows);
    }

    private static Dictionary<string, object?> Changes(EntityEntry entry)
    {
        var changes = new Dictionary<string, object?>(StringComparer.Ordinal);
        foreach (var property in entry.Properties)
        {
            var name = property.Metadata.Name;
            if (Ignored.Contains(name) || property.Metadata.IsPrimaryKey())
            {
                continue;
            }

            switch (entry.State)
            {
                case EntityState.Added:
                    changes[name] = Protect(name, Provider(property, current: true));
                    break;
                case EntityState.Deleted:
                    changes[name] = Protect(name, Provider(property, current: false));
                    break;
                case EntityState.Modified when property.IsModified:
                    var before = Protect(name, Provider(property, current: false));
                    var after = Protect(name, Provider(property, current: true));
                    if (!string.Equals(before, after, StringComparison.Ordinal) || SensitiveData.IsSecret(name))
                    {
                        changes[name] = new { from = before, to = after };
                    }

                    break;
            }
        }

        return changes;
    }

    private static string? Protect(string name, object? value) => SensitiveData.Protect(name, AuditValues.Text(value));

    /// <summary>The value as stored (value objects through their converter), not the CLR object.</summary>
    private static object? Provider(PropertyEntry property, bool current = true)
    {
        var value = current ? property.CurrentValue : property.OriginalValue;
        var converter = property.Metadata.GetTypeMapping().Converter;
        return value is null || converter is null ? value : converter.ConvertToProvider(value);
    }
}
