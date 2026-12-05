using Microsoft.EntityFrameworkCore;
using SouqSharm.SharedKernel.Infrastructure.Persistence;
using SouqSharm.Stores.Application.Abstractions;
using SouqSharm.Stores.Domain.Categories;
using SouqSharm.Stores.Domain.Stores;

namespace SouqSharm.Stores.Infrastructure.Persistence;

/// <summary>Stores tables in schema "stores". Same database as every module; one DbContext and schema per module.</summary>
public sealed class StoresDbContext(DbContextOptions<StoresDbContext> options) : ModuleDbContext(options), IStoresUnitOfWork
{
    public const string SchemaName = "stores";
    public const string StoreNumberSequence = "store_number_seq";

    /// <summary>First store number: SS-100001.</summary>
    public const long StoreNumberStart = 100_001;

    public DbSet<Store> Stores => Set<Store>();

    public DbSet<StoreCategory> Categories => Set<StoreCategory>();

    protected override string Schema => SchemaName;

    protected override void ConfigureModel(ModelBuilder modelBuilder) =>
        modelBuilder.HasSequence<long>(StoreNumberSequence).StartsAt(StoreNumberStart);

    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
    {
        base.ConfigureConventions(configurationBuilder);

        configurationBuilder.Properties<StoreId>().HaveConversion<StoreIdConverter>();
        configurationBuilder.Properties<StoreCategoryId>().HaveConversion<StoreCategoryIdConverter>();
        configurationBuilder.Properties<StoreNumber>().HaveConversion<StoreNumberConverter>().HaveMaxLength(20);
        configurationBuilder.Properties<StoreProfile>().HaveConversion<StoreProfileConverter>().HaveColumnType("jsonb");
    }
}
