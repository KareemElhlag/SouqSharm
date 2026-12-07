using Microsoft.EntityFrameworkCore;
using SouqSharm.Bookables.Application.Abstractions;
using SouqSharm.Bookables.Domain.Bookings;
using SouqSharm.Bookables.Domain.Catalog;
using SouqSharm.Bookables.Domain.Categories;
using SouqSharm.Bookables.Domain.Details;
using SouqSharm.SharedKernel.Infrastructure.Persistence;

namespace SouqSharm.Bookables.Infrastructure.Persistence;

/// <summary>Bookables tables in schema "bookables": items, their categories and booking requests.</summary>
public sealed class BookablesDbContext(DbContextOptions<BookablesDbContext> options) : ModuleDbContext(options), IBookablesUnitOfWork, IJoinsAmbientTransaction
{
    public const string SchemaName = "bookables";
    public const string BookingNumberSequence = "booking_number_seq";

    /// <summary>First booking number: BK-100001.</summary>
    public const long BookingNumberStart = 100_001;

    public DbSet<Bookable> Bookables => Set<Bookable>();

    public DbSet<BookableCategory> Categories => Set<BookableCategory>();

    public DbSet<BookingRequest> Bookings => Set<BookingRequest>();

    protected override string Schema => SchemaName;

    protected override void ConfigureModel(ModelBuilder modelBuilder) =>
        modelBuilder.HasSequence<long>(BookingNumberSequence).StartsAt(BookingNumberStart);

    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
    {
        base.ConfigureConventions(configurationBuilder);

        configurationBuilder.Properties<BookableId>().HaveConversion<BookableIdConverter>();
        configurationBuilder.Properties<BookableCategoryId>().HaveConversion<BookableCategoryIdConverter>();
        configurationBuilder.Properties<BookingRequestId>().HaveConversion<BookingRequestIdConverter>();
        configurationBuilder.Properties<BookableContent>().HaveConversion<BookableContentConverter>().HaveColumnType("jsonb");
        configurationBuilder.Properties<BookableDetails>().HaveConversion<BookableDetailsConverter, BookableDetailsComparer>().HaveColumnType("jsonb");
    }
}
