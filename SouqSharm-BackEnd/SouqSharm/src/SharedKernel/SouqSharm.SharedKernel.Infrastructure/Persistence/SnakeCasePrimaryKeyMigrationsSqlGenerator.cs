using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.EntityFrameworkCore.Migrations.Operations;
using Microsoft.Extensions.DependencyInjection;
using Npgsql.EntityFrameworkCore.PostgreSQL.Migrations;

namespace SouqSharm.SharedKernel.Infrastructure.Persistence;

/// <summary>
/// Wraps Npgsql's migrations SQL generator so every primary key reaches the database as <c>pk_&lt;table&gt;</c>.
/// The snake_case naming convention cannot name the keys of a TPT hierarchy (EF Core has one key name per key, not per
/// table), so those tables would keep EF's default <c>"PK_users"</c>, <c>"PK_individuals"</c>, …. The rewrite is applied
/// to every CREATE TABLE / ADD / DROP PRIMARY KEY, for migrations and for EnsureCreated alike, so names stay consistent
/// for future migrations too. (The C# migration files keep EF's name; the SQL is what counts.)
/// </summary>
internal sealed class SnakeCasePrimaryKeyMigrationsSqlGenerator(IServiceProvider services) : IMigrationsSqlGenerator
{
    private readonly IMigrationsSqlGenerator _inner = ActivatorUtilities.CreateInstance<NpgsqlMigrationsSqlGenerator>(services);

    public IReadOnlyList<MigrationCommand> Generate(
        IReadOnlyList<MigrationOperation> operations,
        IModel? model = null,
        MigrationsSqlGenerationOptions options = MigrationsSqlGenerationOptions.Default)
    {
        ArgumentNullException.ThrowIfNull(operations);

        foreach (var operation in operations)
        {
            switch (operation)
            {
                case CreateTableOperation { PrimaryKey: not null } create:
                    create.PrimaryKey.Name = ToSnakeCase(create.PrimaryKey.Name);
                    break;
                case AddPrimaryKeyOperation add:
                    add.Name = ToSnakeCase(add.Name);
                    break;
                case DropPrimaryKeyOperation drop:
                    drop.Name = ToSnakeCase(drop.Name);
                    break;
            }
        }

        return _inner.Generate(operations, model, options);
    }

    /// <summary>"PK_staff_members" → "pk_staff_members"; anything else unchanged.</summary>
    internal static string ToSnakeCase(string name) =>
        name.StartsWith("PK_", StringComparison.Ordinal) ? "pk_" + name[3..] : name;
}

public static class SouqNamingExtensions
{
    /// <summary>snake_case names for everything, primary keys of TPT tables included (see the generator above).</summary>
    public static DbContextOptionsBuilder UseSouqNaming(this DbContextOptionsBuilder options)
    {
        ArgumentNullException.ThrowIfNull(options);
        return options
            .UseSnakeCaseNamingConvention()
            .ReplaceService<IMigrationsSqlGenerator, SnakeCasePrimaryKeyMigrationsSqlGenerator>();
    }

    public static DbContextOptionsBuilder<TContext> UseSouqNaming<TContext>(this DbContextOptionsBuilder<TContext> options)
        where TContext : DbContext
    {
        ((DbContextOptionsBuilder)options).UseSouqNaming();
        return options;
    }
}
