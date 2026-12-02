using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SouqSharm.Identity.Application.Abstractions;
using SouqSharm.Identity.Domain.Users;
using SouqSharm.Identity.Domain.ValueObjects;

namespace SouqSharm.Identity.Infrastructure.Persistence.Configurations;

internal sealed class UserConfiguration : IEntityTypeConfiguration<User>
{
    public void Configure(EntityTypeBuilder<User> builder)
    {
        builder.ToTable("users");
        builder.UseTptMappingStrategy();

        builder.HasKey(u => u.Id);
        builder.Property(u => u.Id).ValueGeneratedNever();

        builder.Property(u => u.AccountType).HasConversion<string>().HasMaxLength(20);
        builder.Property(u => u.Status).HasConversion<string>().HasMaxLength(20);
        builder.Property(u => u.PreferredLanguage).HasConversion<string>().HasMaxLength(20);

        // Both are set for individuals and staff; a merchant may have only one (never neither: domain rule + check).
        builder.Property(u => u.Email).HasColumnType("citext");
        builder.Property(u => u.PhoneNumber).HasMaxLength(16);
        builder.ToTable(t => t.HasCheckConstraint("ck_users_email_or_phone", "email IS NOT NULL OR phone_number IS NOT NULL"));
        builder.Property(u => u.PasswordHash).HasMaxLength(500).IsRequired();

        // Unique among live accounts; a deleted account frees its email/phone.
        builder.HasIndex(u => u.Email).IsUnique().HasFilter("is_deleted = false").HasDatabaseName(IdentityConstraints.UniqueEmail);
        builder.HasIndex(u => u.PhoneNumber).IsUnique().HasFilter("is_deleted = false").HasDatabaseName(IdentityConstraints.UniquePhone);
        builder.HasIndex(u => new { u.AccountType, u.Status });

        builder.Property(u => u.FailedLoginCount).HasDefaultValue(0);

        // Row version (Version → xmin) comes from the shared convention for every aggregate (ModuleDbContext).
        builder.Property(u => u.AcceptedTermsVersion).HasMaxLength(20);
        builder.Ignore(u => u.IsVerified);

        // Suspension: why, by whom, when (cleared on reactivation).
        builder.Property(u => u.SuspensionReason).HasMaxLength(User.MaxSuspensionReasonLength);
    }
}
