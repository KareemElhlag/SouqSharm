using System.Reflection;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata;
using SouqSharm.Identity.Domain.Users;
using SouqSharm.Identity.Infrastructure.Persistence;
using SouqSharm.SharedKernel.Infrastructure.Auditing;
using SouqSharm.SharedKernel.Infrastructure.Persistence;
using SouqSharm.SharedServices.NotificationCenter.Domain.Outbox;
using SouqSharm.SharedServices.NotificationCenter.Infrastructure.Persistence;

namespace SouqSharm.ArchitectureTests;

/// <summary>
/// Every aggregate has a row version (Version → PostgreSQL xmin, optimistic concurrency) in every module model, through
/// the shared convention, and no aggregate class is left out of a model (docs/build/12-concurrency-and-transactions.md).
/// </summary>
public sealed class RowVersionTests
{
    private static readonly Type[] Contexts =
    [
        typeof(AccountsDbContext),
        typeof(NotificationCenterDbContext),
        typeof(AuditDbContext),
        typeof(SouqSharm.Stores.Infrastructure.Persistence.StoresDbContext),
        typeof(SouqSharm.Listings.Infrastructure.Persistence.ListingsDbContext),
        typeof(SouqSharm.Reviews.Infrastructure.Persistence.ReviewsDbContext),
        typeof(SouqSharm.Commerce.Infrastructure.Persistence.CommerceDbContext),
        typeof(SouqSharm.Bookables.Infrastructure.Persistence.BookablesDbContext),
    ];

    private static readonly Assembly[] DomainAssemblies =
    [
        typeof(User).Assembly,
        typeof(OutboxMessage).Assembly,
        typeof(SouqSharm.Stores.Domain.Stores.Store).Assembly,
        typeof(SouqSharm.Listings.Domain.Products.Product).Assembly,
        typeof(SouqSharm.Reviews.Domain.Reviews.Review).Assembly,
        typeof(SouqSharm.Commerce.Domain.Carts.Cart).Assembly,
    ];

    [Fact]
    public void EveryAggregate_InEveryModuleModel_HasVersionMappedToXmin()
    {
        var problems = new List<string>();
        foreach (var model in Contexts.Select(BuildModel))
        {
            foreach (var entity in model.GetEntityTypes().Where(e => ModelBuilderExtensions.IsAggregateRoot(e.ClrType)))
            {
                var version = entity.GetRootType().FindProperty("Version");
                if (version is null
                    || !version.IsConcurrencyToken
                    || version.ValueGenerated != ValueGenerated.OnAddOrUpdate
                    || version.GetColumnName() != ModelBuilderExtensions.RowVersionColumn)
                {
                    problems.Add($"{entity.DisplayName()}: Version must be a row version mapped to xmin");
                }
            }
        }

        Assert.True(problems.Count == 0, string.Join(Environment.NewLine, problems));
    }

    [Fact]
    public void EveryAggregateClass_IsMappedInAModuleModel()
    {
        var mapped = Contexts.Select(BuildModel).SelectMany(m => m.GetEntityTypes()).Select(e => e.ClrType).ToHashSet();
        var missing = DomainAssemblies
            .SelectMany(a => a.GetTypes())
            .Where(t => t is { IsClass: true, IsAbstract: false } && ModelBuilderExtensions.IsAggregateRoot(t) && !mapped.Contains(t))
            .Select(t => t.FullName)
            .ToList();

        Assert.True(missing.Count == 0, "Aggregates without a mapping (and so without a row version): " + string.Join(", ", missing));
    }

    private static IModel BuildModel(Type contextType)
    {
        // The model only: no database connection is opened.
        var builder = (DbContextOptionsBuilder)Activator.CreateInstance(typeof(DbContextOptionsBuilder<>).MakeGenericType(contextType))!;
        builder.UseNpgsql("Host=localhost;Database=model_only").UseSnakeCaseNamingConvention();
        using var context = (DbContext)Activator.CreateInstance(contextType, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic, null, [builder.Options], null)!;

        // The design-time model keeps every annotation (column names), like the one migrations are built from.
        return context.GetService<IDesignTimeModel>().Model;
    }
}
