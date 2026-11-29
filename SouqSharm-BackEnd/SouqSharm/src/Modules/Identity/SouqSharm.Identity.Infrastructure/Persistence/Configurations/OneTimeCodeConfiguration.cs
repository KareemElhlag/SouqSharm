using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SouqSharm.Identity.Domain.Users;
using SouqSharm.Identity.Domain.Verification;

namespace SouqSharm.Identity.Infrastructure.Persistence.Configurations;

internal sealed class OneTimeCodeConfiguration : IEntityTypeConfiguration<OneTimeCode>
{
    public void Configure(EntityTypeBuilder<OneTimeCode> builder)
    {
        builder.ToTable("one_time_codes");
        builder.HasKey(c => c.Id);
        builder.Property(c => c.Id).ValueGeneratedNever();

        builder.HasOne<User>().WithMany().HasForeignKey(c => c.UserId).OnDelete(DeleteBehavior.Cascade);

        builder.Property(c => c.Purpose).HasConversion<string>().HasMaxLength(30);
        builder.Property(c => c.Channel).HasConversion<string>().HasMaxLength(10);
        builder.Property(c => c.Destination).HasMaxLength(OneTimeCode.MaxDestinationLength).IsRequired();
        builder.Property(c => c.CodeHash).HasMaxLength(64).IsRequired();

        // Parallel guesses on one code: each save checks nobody changed the counter/consumption first,
        // so N simultaneous wrong guesses cannot all slip under the attempt limit.
        builder.Property(c => c.FailedAttempts).IsConcurrencyToken();
        builder.Property(c => c.ConsumedAtUtc).IsConcurrencyToken();

        builder.HasIndex(c => new { c.UserId, c.Purpose, c.CreatedAtUtc });
        builder.HasIndex(c => new { c.Destination, c.Purpose, c.CreatedAtUtc });
    }
}
