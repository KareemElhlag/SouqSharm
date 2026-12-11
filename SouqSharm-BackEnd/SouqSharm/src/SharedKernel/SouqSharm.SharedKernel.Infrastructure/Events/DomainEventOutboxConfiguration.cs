using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace SouqSharm.SharedKernel.Infrastructure.Events;

/// <summary>
/// Maps the two domain-event outbox tables. Every module DbContext maps them (so the producing context can insert
/// the outbox row, and a consumer its processed row, inside its own transaction), but only PlatformSettingsDbContext
/// owns them: everywhere else they are excluded from migrations, exactly like the shared audit table. One table pair
/// in schema "platform" instead of one outbox per module schema: atomicity comes from inserting through the
/// producing context's own connection/transaction (the table's schema does not matter inside one database), and a
/// single table gives one dispatcher, one FIFO order and one place to inspect Dead rows. The cost is a shared
/// platform table every module writes to, the same trade-off the audit trail already makes.
/// </summary>
public static class DomainEventOutboxModelBuilderExtensions
{
    public const string Schema = "platform";
    public const string OutboxTable = "domain_event_outbox";
    public const string ProcessedTable = "domain_event_processed";

    /// <param name="ownsTables">True only for PlatformSettingsDbContext, which creates/migrates the tables.</param>
    /// <param name="schema">Schema override for providers without schemas (SQLite tests pass null).</param>
    public static ModelBuilder ApplyDomainEventOutbox(this ModelBuilder modelBuilder, bool ownsTables, string? schema = Schema)
    {
        ArgumentNullException.ThrowIfNull(modelBuilder);
        modelBuilder.ApplyConfiguration(new DomainEventOutboxEntryConfiguration(ownsTables, schema));
        modelBuilder.ApplyConfiguration(new ProcessedDomainEventConfiguration(ownsTables, schema));
        return modelBuilder;
    }

    private sealed class DomainEventOutboxEntryConfiguration(bool ownsTable, string? schema)
        : IEntityTypeConfiguration<DomainEventOutboxEntry>
    {
        public void Configure(EntityTypeBuilder<DomainEventOutboxEntry> builder)
        {
            builder.ToTable(OutboxTable, schema, table =>
            {
                if (!ownsTable)
                {
                    table.ExcludeFromMigrations();
                }
            });
            builder.HasKey(e => e.Id);
            builder.Property(e => e.Id).ValueGeneratedNever();
            builder.Property(e => e.EventType).HasMaxLength(DomainEventOutboxEntry.MaxEventTypeLength).IsRequired();
            builder.Property(e => e.Payload).HasColumnType("jsonb").IsRequired();
            builder.Property(e => e.Status).HasConversion<string>().HasMaxLength(20).IsRequired();
            builder.Property(e => e.LastError).HasMaxLength(DomainEventOutboxEntry.MaxErrorLength);

            // The dispatcher's claim query: due Pending rows in creation order. Partial, so dispatched/dead
            // history never slows the claim down.
            builder.HasIndex(e => new { e.NextAttemptAtUtc, e.CreatedAtUtc })
                .HasFilter("status = 'Pending'");

            // The retention clean-up's scans (DomainEventOutboxCleanup): oldest final rows first, per final state.
            builder.HasIndex(e => e.DispatchedAtUtc)
                .HasFilter("status = 'Dispatched'");
            builder.HasIndex(e => e.DeadAtUtc)
                .HasFilter("status = 'Dead'");
        }
    }

    private sealed class ProcessedDomainEventConfiguration(bool ownsTable, string? schema)
        : IEntityTypeConfiguration<ProcessedDomainEvent>
    {
        public void Configure(EntityTypeBuilder<ProcessedDomainEvent> builder)
        {
            builder.ToTable(ProcessedTable, schema, table =>
            {
                if (!ownsTable)
                {
                    table.ExcludeFromMigrations();
                }
            });
            builder.HasKey(e => new { e.Consumer, e.EventId });
            builder.Property(e => e.Consumer).HasMaxLength(ProcessedDomainEvent.MaxConsumerLength).IsRequired();
            builder.Property(e => e.EventId).ValueGeneratedNever();
            builder.HasIndex(e => e.ProcessedAtUtc);
        }
    }
}

/// <summary>Configuration section "DomainEvents:Outbox".</summary>
public sealed class DomainEventOutboxSettings
{
    public const string SectionName = "DomainEvents:Outbox";

    /// <summary>Events claimed per round (other instances skip locked rows).</summary>
    public int BatchSize { get; set; } = 20;

    /// <summary>How often the worker looks for due events.</summary>
    public int PollSeconds { get; set; } = 2;

    /// <summary>Wait before the second attempt; doubles per failed round up to <see cref="MaxRetrySeconds"/>.</summary>
    public int BaseRetrySeconds { get; set; } = 5;

    public int MaxRetrySeconds { get; set; } = 300;

    /// <summary>Off switch for the retention clean-up worker, without a deploy (Identity:Cleanup pattern).</summary>
    public bool CleanupEnabled { get; set; } = true;

    /// <summary>Dispatched rows older than this (by dispatched time) are deleted by the retention clean-up.</summary>
    public int DispatchedRetentionDays { get; set; } = 30;

    /// <summary>
    /// Processed records older than this are deleted, but only once their event is no longer Pending: a pending
    /// event never loses the record that keeps its redelivery from re-invoking a succeeded consumer.
    /// </summary>
    public int ProcessedRetentionDays { get; set; } = 30;

    /// <summary>Dead rows are kept this long (by death time) for manual inspection/replay, then deleted.</summary>
    public int DeadRetentionDays { get; set; } = 90;

    /// <summary>Rows deleted per statement; each batch is its own short transaction, so the table is never locked long.</summary>
    public int CleanupBatchSize { get; set; } = 500;

    /// <summary>
    /// Most batches per category in one clean-up run: bounds a run after a long accumulation; whatever remains
    /// goes on the next run (the run logs when the cap was hit).
    /// </summary>
    public int CleanupMaxBatchesPerRun { get; set; } = 200;

    /// <summary>How often the retention clean-up runs.</summary>
    public int CleanupIntervalHours { get; set; } = 24;

    public void Validate()
    {
        if (BatchSize <= 0 || PollSeconds <= 0 || BaseRetrySeconds <= 0 || MaxRetrySeconds < BaseRetrySeconds
            || DispatchedRetentionDays <= 0 || ProcessedRetentionDays <= 0 || DeadRetentionDays <= 0
            || CleanupBatchSize <= 0 || CleanupMaxBatchesPerRun <= 0 || CleanupIntervalHours <= 0)
        {
            throw new InvalidOperationException($"{SectionName}: batch/poll/retry/retention/clean-up values must be greater than zero and max retry must not be below base retry.");
        }
    }
}
