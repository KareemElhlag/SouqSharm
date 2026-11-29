using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SouqSharm.Identity.Domain.Sessions;
using SouqSharm.Identity.Domain.Users;

namespace SouqSharm.Identity.Infrastructure.Persistence.Configurations;

internal sealed class UserSessionConfiguration : IEntityTypeConfiguration<UserSession>
{
    public void Configure(EntityTypeBuilder<UserSession> builder)
    {
        builder.ToTable("user_sessions");
        builder.HasKey(s => s.Id);
        builder.Property(s => s.Id).ValueGeneratedNever();

        builder.HasOne<User>().WithMany().HasForeignKey(s => s.UserId).OnDelete(DeleteBehavior.Cascade);

        builder.Property(s => s.ClientType).HasConversion<string>().HasMaxLength(10);
        builder.Property(s => s.RevokeReason).HasConversion<string>().HasMaxLength(30);
        builder.Property(s => s.DeviceName).HasMaxLength(UserSession.MaxDeviceNameLength);
        builder.Property(s => s.UserAgent).HasMaxLength(UserSession.MaxUserAgentLength);
        builder.Property(s => s.IpAddress).HasMaxLength(UserSession.MaxIpAddressLength);

        // "Active sessions of this user" (login cap, sessions list, logout everywhere).
        builder.HasIndex(s => new { s.UserId, s.RevokedAtUtc, s.ExpiresAtUtc });
    }
}

internal sealed class RefreshTokenConfiguration : IEntityTypeConfiguration<RefreshToken>
{
    public void Configure(EntityTypeBuilder<RefreshToken> builder)
    {
        builder.ToTable("refresh_tokens");
        builder.HasKey(t => t.Id);
        builder.Property(t => t.Id).ValueGeneratedNever();

        builder.HasOne<UserSession>().WithMany().HasForeignKey(t => t.SessionId).OnDelete(DeleteBehavior.Cascade);

        // SHA-256, base64url = 43 characters.
        builder.Property(t => t.TokenHash).HasMaxLength(64).IsRequired();
        builder.HasIndex(t => t.TokenHash).IsUnique().HasDatabaseName("ux_refresh_tokens_token_hash");
        builder.HasIndex(t => t.SessionId);

        // Single use, enforced by the database: UPDATE … WHERE used_at_utc IS NULL. The loser of a race gets a
        // concurrency conflict instead of a second valid token chain.
        builder.Property(t => t.UsedAtUtc).IsConcurrencyToken();
        builder.Ignore(t => t.IsUsed);
    }
}
