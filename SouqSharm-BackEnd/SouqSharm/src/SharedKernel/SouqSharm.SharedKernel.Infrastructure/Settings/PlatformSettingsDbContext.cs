using Microsoft.EntityFrameworkCore;
using SouqSharm.SharedKernel.Domain;
using SouqSharm.SharedKernel.Infrastructure.Persistence;

namespace SouqSharm.SharedKernel.Infrastructure.Settings;

/// <summary>
/// One platform setting the team changed at runtime (key → JSON value). Audited: every change is written to the audit
/// trail with its old and new value, in the same transaction.
/// </summary>
[Audited]
public sealed class PlatformSetting
{
    public const int MaxKeyLength = 100;

    public PlatformSetting(string key, string value, Guid? updatedBy, DateTimeOffset now)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(key);
        ArgumentException.ThrowIfNullOrWhiteSpace(value);
        Key = key;
        Value = value;
        UpdatedBy = updatedBy;
        UpdatedAtUtc = now;
    }

    /// <summary>Required by EF Core.</summary>
    private PlatformSetting()
    {
        Key = string.Empty;
        Value = string.Empty;
    }

    public string Key { get; private set; }

    /// <summary>The value as JSON (a string, a list or an object).</summary>
    public string Value { get; private set; }

    public DateTimeOffset UpdatedAtUtc { get; private set; }

    public Guid? UpdatedBy { get; private set; }

    public void Change(string value, Guid? updatedBy, DateTimeOffset now)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(value);
        Value = value;
        UpdatedBy = updatedBy;
        UpdatedAtUtc = now;
    }
}

/// <summary>Owner of schema "platform": the runtime settings table (platform.settings).</summary>
public sealed class PlatformSettingsDbContext(DbContextOptions<PlatformSettingsDbContext> options) : ModuleDbContext(options)
{
    public const string SchemaName = "platform";

    public DbSet<PlatformSetting> Settings => Set<PlatformSetting>();

    protected override string Schema => SchemaName;

    protected override void ConfigureModel(ModelBuilder modelBuilder) =>
        modelBuilder.Entity<PlatformSetting>(setting =>
        {
            setting.ToTable("settings");
            setting.HasKey(s => s.Key);
            setting.Property(s => s.Key).HasMaxLength(PlatformSetting.MaxKeyLength).ValueGeneratedNever();
            setting.Property(s => s.Value).HasColumnType("jsonb").IsRequired();
        });
}

/// <summary>A stored setting as read back.</summary>
public sealed record StoredSetting(string Key, string Value, DateTimeOffset UpdatedAtUtc, Guid? UpdatedBy);

/// <summary>Reads and writes platform.settings. Values are JSON; their meaning and validation belong to the host.</summary>
public sealed class PlatformSettingsStore(PlatformSettingsDbContext context, SouqSharm.SharedKernel.Abstractions.IClock clock)
{
    public async Task<IReadOnlyDictionary<string, StoredSetting>> LoadAsync(CancellationToken cancellationToken = default)
    {
        var rows = await context.Settings.AsNoTracking().ToListAsync(cancellationToken).ConfigureAwait(false);
        return rows.ToDictionary(r => r.Key, r => new StoredSetting(r.Key, r.Value, r.UpdatedAtUtc, r.UpdatedBy), StringComparer.Ordinal);
    }

    /// <summary>Sets (JSON value) or removes (null) each key, all in one save. The audit trail records old and new values.</summary>
    public async Task SaveAsync(IReadOnlyDictionary<string, string?> changes, Guid actorId, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(changes);
        var keys = changes.Keys.ToList();
        var existing = await context.Settings.Where(s => keys.Contains(s.Key)).ToDictionaryAsync(s => s.Key, StringComparer.Ordinal, cancellationToken).ConfigureAwait(false);
        var now = clock.UtcNow;

        foreach (var (key, value) in changes)
        {
            if (existing.TryGetValue(key, out var row))
            {
                if (value is null)
                {
                    context.Settings.Remove(row);
                }
                else if (!string.Equals(row.Value, value, StringComparison.Ordinal))
                {
                    row.Change(value, actorId, now);
                }
            }
            else if (value is not null)
            {
                context.Settings.Add(new PlatformSetting(key, value, actorId, now));
            }
        }

        await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
    }
}
