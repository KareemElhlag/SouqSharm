using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;
using SouqSharm.Commerce.Application.Abstractions;
using SouqSharm.Commerce.Domain.Carts;
using SouqSharm.Commerce.Domain.Orders;
using SouqSharm.SharedKernel.Infrastructure.Persistence;
using SouqSharm.SharedKernel.Primitives;

namespace SouqSharm.Commerce.Infrastructure.Persistence;

/// <summary>Commerce tables in schema "commerce": carts and purchase requests.</summary>
public sealed class CommerceDbContext(DbContextOptions<CommerceDbContext> options) : ModuleDbContext(options), ICommerceUnitOfWork
{
    public const string SchemaName = "commerce";
    public const string OrderNumberSequence = "order_number_seq";

    /// <summary>First request number: SO-100001.</summary>
    public const long OrderNumberStart = 100_001;

    public DbSet<Cart> Carts => Set<Cart>();

    public DbSet<OrderRequest> Orders => Set<OrderRequest>();

    protected override string Schema => SchemaName;

    protected override void ConfigureModel(ModelBuilder modelBuilder) =>
        modelBuilder.HasSequence<long>(OrderNumberSequence).StartsAt(OrderNumberStart);

    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
    {
        base.ConfigureConventions(configurationBuilder);
        configurationBuilder.Properties<CartId>().HaveConversion<CartIdConverter>();
        configurationBuilder.Properties<OrderRequestId>().HaveConversion<OrderRequestIdConverter>();
    }
}

internal sealed class CartIdConverter() : ValueConverter<CartId, Guid>(id => id.Value, value => new CartId(value));

internal sealed class OrderRequestIdConverter() : ValueConverter<OrderRequestId, Guid>(id => id.Value, value => new OrderRequestId(value));

/// <summary>The copied extras of an order line as a jsonb array (never changes after checkout).</summary>
internal sealed class OrderExtrasConverter() : ValueConverter<List<OrderLineExtra>, string>(list => ToJson(list), json => FromJson(json))
{
    public static readonly ValueComparer<List<OrderLineExtra>> Comparer = new(
        (a, b) => (a ?? new List<OrderLineExtra>()).SequenceEqual(b ?? new List<OrderLineExtra>()),
        list => list.Count,
        list => list.ToList());

    private static string ToJson(List<OrderLineExtra> list) => JsonSerializer.Serialize(list.Select(e => new Stored(
        e.ExtraId,
        e.Name.Values.ToDictionary(p => p.Key.ToIsoCode(), p => p.Value),
        e.Price.Amount,
        e.Price.Currency.Code)).ToList());

    private static List<OrderLineExtra> FromJson(string json) =>
        (JsonSerializer.Deserialize<List<Stored>>(json) ?? []).Select(s => new OrderLineExtra(
            s.Id,
            LocalizedText.Create(s.Name.Where(p => LanguageCodeExtensions.TryParseIsoCode(p.Key, out _))
                .ToDictionary(p => { LanguageCodeExtensions.TryParseIsoCode(p.Key, out var l); return l; }, p => p.Value)).Value,
            Money.Create(s.Amount, Currency.FromCode(s.Currency).Value).Value)).ToList();

    private sealed record Stored(Guid Id, Dictionary<string, string> Name, decimal Amount, string Currency);
}

internal sealed class CartConfiguration : IEntityTypeConfiguration<Cart>
{
    public void Configure(EntityTypeBuilder<Cart> builder)
    {
        builder.ToTable("carts");
        builder.HasKey(c => c.Id);
        builder.Property(c => c.Id).ValueGeneratedNever();
        builder.Property(c => c.Type).HasConversion<string>().HasMaxLength(20);
        builder.HasIndex(c => new { c.CustomerId, c.Type }).IsUnique().HasDatabaseName(CommerceConstraints.UniqueCart);

        builder.HasMany(c => c.Lines).WithOne().HasForeignKey("CartId").OnDelete(DeleteBehavior.Cascade);
        builder.Navigation(c => c.Lines).UsePropertyAccessMode(PropertyAccessMode.Field);
    }
}

internal sealed class CartLineConfiguration : IEntityTypeConfiguration<CartLine>
{
    public void Configure(EntityTypeBuilder<CartLine> builder)
    {
        builder.ToTable("cart_lines", t => t.HasCheckConstraint("ck_cart_lines_quantity", "quantity > 0"));
        builder.HasKey(l => l.Id);
        builder.Property(l => l.Id).ValueGeneratedNever();
        builder.Ignore(l => l.ExtraIds);
        builder.Property<List<Guid>>("_extraIds")
            .HasField("_extraIds")
            .UsePropertyAccessMode(PropertyAccessMode.Field)
            .HasColumnName("extra_ids")
            .HasColumnType("uuid[]")
            .IsRequired();
        builder.MapMoney(l => l.UnitPriceSeen);
    }
}

internal sealed class OrderRequestConfiguration : IEntityTypeConfiguration<OrderRequest>
{
    public void Configure(EntityTypeBuilder<OrderRequest> builder)
    {
        builder.ToTable("order_requests");
        builder.HasKey(o => o.Id);
        builder.Property(o => o.Id).ValueGeneratedNever();
        builder.Property(o => o.Number).HasMaxLength(20).IsRequired();
        builder.HasIndex(o => o.Number).IsUnique().HasDatabaseName(CommerceConstraints.UniqueNumber);
        builder.Property(o => o.IdempotencyKey).HasMaxLength(100).IsRequired();
        builder.HasIndex(o => new { o.CustomerId, o.IdempotencyKey, o.StoreId }).IsUnique().HasDatabaseName(CommerceConstraints.UniqueCheckout);
        builder.Property(o => o.CustomerName).HasMaxLength(201).IsRequired();
        builder.Property(o => o.CustomerLanguage).HasMaxLength(5).IsRequired();
        builder.Property(o => o.StoreNumber).HasMaxLength(20).IsRequired();
        builder.Property(o => o.Currency).IsRequired();
        builder.Property(o => o.Status).HasConversion<string>().HasMaxLength(20);
        builder.MapMoney(o => o.Subtotal);
        builder.MapMoney(o => o.Discount);
        builder.MapMoney(o => o.Total);
        builder.MapMoney(o => o.EstimateTotal);
        builder.Ignore(o => o.IsOpen);

        builder.HasIndex(o => new { o.Status, o.CreatedAtUtc });
        builder.HasIndex(o => new { o.StoreId, o.CreatedAtUtc });
        builder.HasIndex(o => new { o.CustomerId, o.CreatedAtUtc });

        builder.HasMany(o => o.Lines).WithOne().HasForeignKey("OrderRequestId").OnDelete(DeleteBehavior.Cascade);
        builder.HasMany(o => o.StatusLog).WithOne().HasForeignKey("OrderRequestId").OnDelete(DeleteBehavior.Cascade);
        builder.Navigation(o => o.Lines).UsePropertyAccessMode(PropertyAccessMode.Field);
        builder.Navigation(o => o.StatusLog).UsePropertyAccessMode(PropertyAccessMode.Field);
    }
}

internal sealed class OrderLineConfiguration : IEntityTypeConfiguration<OrderLine>
{
    public void Configure(EntityTypeBuilder<OrderLine> builder)
    {
        builder.ToTable("order_request_lines");
        builder.HasKey(l => l.Id);
        builder.Property(l => l.Id).ValueGeneratedNever();
        builder.Property(l => l.Name).IsRequired();
        builder.Property(l => l.VariantLabel).HasMaxLength(100);
        builder.MapMoney(l => l.UnitPrice);
        builder.MapMoney(l => l.UnitDiscount);
        builder.MapMoney(l => l.ExtrasUnitPrice);
        builder.MapMoney(l => l.Subtotal);
        builder.MapMoney(l => l.Discount);
        builder.MapMoney(l => l.Total);
        builder.Ignore(l => l.Extras);
        builder.Property<List<OrderLineExtra>>("_extras")
            .HasField("_extras")
            .UsePropertyAccessMode(PropertyAccessMode.Field)
            .HasColumnName("extras")
            .HasConversion(new OrderExtrasConverter(), OrderExtrasConverter.Comparer)
            .HasColumnType("jsonb")
            .IsRequired();
    }
}

internal sealed class OrderStatusChangeConfiguration : IEntityTypeConfiguration<OrderStatusChange>
{
    public void Configure(EntityTypeBuilder<OrderStatusChange> builder)
    {
        builder.ToTable("order_status_log");
        builder.HasKey(c => c.Id);
        builder.Property(c => c.Id).ValueGeneratedNever();
        builder.Property(c => c.From).HasConversion<string>().HasMaxLength(20);
        builder.Property(c => c.To).HasConversion<string>().HasMaxLength(20);
        builder.Property(c => c.Note).HasMaxLength(OrderRequest.MaxNoteLength);
    }
}

public static class CommerceConstraints
{
    public const string UniqueCart = "ux_carts_customer_type";
    public const string UniqueNumber = "ux_order_requests_number";
    public const string UniqueCheckout = "ux_order_requests_customer_key_store";
}
