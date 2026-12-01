using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace SouqSharm.SharedKernel.Infrastructure.Auditing;

/// <summary>
/// Every module DbContext maps the audit table (so entity changes are audited in the same transaction), but only
/// <see cref="AuditDbContext"/> creates or migrates it. No parameterless constructor on purpose: configuration scanning
/// must not pick it up twice.
/// </summary>
internal sealed class AuditEntryConfiguration(bool ownsTable) : IEntityTypeConfiguration<AuditEntry>
{
    public const string Schema = "audit";
    public const string Table = "audit_entries";

    public void Configure(EntityTypeBuilder<AuditEntry> builder)
    {
        builder.ToTable(Table, Schema, table =>
        {
            if (!ownsTable)
            {
                table.ExcludeFromMigrations();
            }
        });
        builder.HasKey(e => e.Id);
        builder.Property(e => e.Id).ValueGeneratedNever();
        builder.Property(e => e.Action).HasMaxLength(AuditEntry.MaxActionLength).IsRequired();
        builder.Property(e => e.ActorType).HasMaxLength(10).IsRequired();
        builder.Property(e => e.EntityType).HasMaxLength(AuditEntry.MaxEntityTypeLength);
        builder.Property(e => e.EntityId).HasMaxLength(AuditEntry.MaxEntityIdLength);
        builder.Property(e => e.Details).HasColumnType("jsonb");
        builder.Property(e => e.TraceId).HasMaxLength(32);
        builder.Property(e => e.IpAddress).HasMaxLength(AuditEntry.MaxIpAddressLength);
        builder.Property(e => e.UserAgent).HasMaxLength(AuditEntry.MaxUserAgentLength);

        builder.HasIndex(e => e.OccurredAtUtc);
        builder.HasIndex(e => new { e.ActorUserId, e.OccurredAtUtc });
        builder.HasIndex(e => new { e.EntityType, e.EntityId });
    }
}
