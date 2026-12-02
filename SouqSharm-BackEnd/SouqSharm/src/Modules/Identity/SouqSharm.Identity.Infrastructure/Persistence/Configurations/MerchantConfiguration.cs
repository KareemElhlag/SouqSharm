using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SouqSharm.Identity.Domain.Merchants;
using SouqSharm.Identity.Domain.ValueObjects;

namespace SouqSharm.Identity.Infrastructure.Persistence.Configurations;

/// <summary>identity.merchants (TPT child of users). The store lives in the Stores module, linked by user id.</summary>
internal sealed class MerchantConfiguration : IEntityTypeConfiguration<Merchant>
{
    public void Configure(EntityTypeBuilder<Merchant> builder)
    {
        builder.ToTable("merchants");

        builder.Property(m => m.FirstName).HasMaxLength(PersonName.MaxLength).IsRequired();
        builder.Property(m => m.LastName).HasMaxLength(PersonName.MaxLength).IsRequired();
        builder.Ignore(m => m.DisplayName);
    }
}
