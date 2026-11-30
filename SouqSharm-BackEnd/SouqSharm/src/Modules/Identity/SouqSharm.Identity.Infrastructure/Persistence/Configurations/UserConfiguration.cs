using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SouqSharm.Identity.Application.Abstractions;
using SouqSharm.Identity.Domain.Users;
using SouqSharm.Identity.Domain.ValueObjects;

namespace SouqSharm.Identity.Infrastructure.Persistence.Configurations;

internal sealed class UserConfiguration : IEntityTypeConfiguration<User>
{
    /// <summary>Shadow property mapped to xmin.</summary>
    public const string RowVersion = "RowVersion";

    public void Configure(EntityTypeBuilder<User> builder)
    {
        builder.ToTable("users");
        builder.UseTptMappingStrategy();

        builder.HasKey(u => u.Id);
        builder.Property(u => u.Id).ValueGeneratedNever();

        builder.Property(u => u.AccountType).HasConversion<string>().HasMaxLength(20);
        builder.Property(u => u.Status).HasConversion<string>().HasMaxLength(20);
        builder.Property(u => u.PreferredLanguage).HasConversion<string>().HasMaxLength(20);

        builder.Property(u => u.Email).HasColumnType("citext").IsRequired();
        builder.Property(u => u.PhoneNumber).HasMaxLength(16).IsRequired();
        builder.Property(u => u.PasswordHash).HasMaxLength(500).IsRequired();

        // Unique among live accounts; a deleted account frees its email/phone.
        builder.HasIndex(u => u.Email).IsUnique().HasFilter("is_deleted = false").HasDatabaseName(IdentityConstraints.UniqueEmail);
        builder.HasIndex(u => u.PhoneNumber).IsUnique().HasFilter("is_deleted = false").HasDatabaseName(IdentityConstraints.UniquePhone);
        builder.HasIndex(u => new { u.AccountType, u.Status });

        builder.Property(u => u.FailedLoginCount).HasDefaultValue(0);

        // Optimistic concurrency on the account row: PostgreSQL's xmin system column (changes on every update, never
        // created by EF). Two requests that read the same version cannot both save: the second gets
        // ConcurrencyConflictException (e.g. parallel failed logins can no longer lose increments and skip the lockout).
        builder.Property<uint>(RowVersion).HasColumnName("xmin").HasColumnType("xid").IsRowVersion();
        builder.Property(u => u.AcceptedTermsVersion).HasMaxLength(20);
        builder.Ignore(u => u.IsVerified);
    }
}
