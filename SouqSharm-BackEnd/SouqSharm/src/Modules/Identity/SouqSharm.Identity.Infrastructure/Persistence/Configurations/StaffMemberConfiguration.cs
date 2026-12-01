using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SouqSharm.Identity.Domain.Staff;

namespace SouqSharm.Identity.Infrastructure.Persistence.Configurations;

internal sealed class StaffMemberConfiguration : IEntityTypeConfiguration<StaffMember>
{
    public void Configure(EntityTypeBuilder<StaffMember> builder)
    {
        builder.ToTable("staff_members");

        builder.Property(s => s.DisplayName).HasMaxLength(201).IsRequired();
        builder.Ignore(s => s.Permissions);
        builder.Property<List<string>>("_permissions")
            .HasField("_permissions")
            .UsePropertyAccessMode(PropertyAccessMode.Field)
            .HasColumnName("permissions")
            .HasColumnType("text[]")
            .IsRequired();
    }
}
