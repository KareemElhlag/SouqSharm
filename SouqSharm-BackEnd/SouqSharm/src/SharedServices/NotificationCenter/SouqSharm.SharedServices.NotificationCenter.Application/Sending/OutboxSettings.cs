namespace SouqSharm.SharedServices.NotificationCenter.Application.Sending;

/// <summary>Configuration section "Notifications:Outbox".</summary>
public sealed class OutboxSettings
{
    public const string SectionName = "Notifications:Outbox";

    /// <summary>Messages claimed per round (other instances skip locked rows).</summary>
    public int BatchSize { get; set; } = 20;

    /// <summary>How often the dispatcher looks for due messages when nobody woke it up.</summary>
    public int PollSeconds { get; set; } = 2;

    public int MaxAttempts { get; set; } = 5;

    /// <summary>Wait before attempt 2, 3, …; the last value repeats.</summary>
    public int[] RetryMinutes { get; set; } = [1, 5, 15, 60, 240];

    /// <summary>Read in-app notifications older than this are deleted.</summary>
    public int ReadNotificationRetentionDays { get; set; } = 90;

    /// <summary>Sent, dead and expired outbox rows older than this are deleted.</summary>
    public int CompletedMessageRetentionDays { get; set; } = 30;

    /// <summary>Rows deleted per clean-up statement; each batch is its own short transaction, so no table is locked long.</summary>
    public int CleanupBatchSize { get; set; } = 500;

    /// <summary>
    /// Most batches per category in one clean-up run: bounds a run after a long accumulation; whatever remains
    /// goes on the next run (the run logs when the cap was hit).
    /// </summary>
    public int CleanupMaxBatchesPerRun { get; set; } = 200;

    public IReadOnlyList<TimeSpan> RetryDelays => RetryMinutes.Select(m => TimeSpan.FromMinutes(m)).ToArray();

    public void Validate()
    {
        if (BatchSize <= 0 || PollSeconds <= 0 || MaxAttempts <= 0 || RetryMinutes.Length == 0 || RetryMinutes.Any(m => m <= 0)
            || ReadNotificationRetentionDays <= 0 || CompletedMessageRetentionDays <= 0
            || CleanupBatchSize <= 0 || CleanupMaxBatchesPerRun <= 0)
        {
            throw new InvalidOperationException($"{SectionName}: every value must be greater than zero and RetryMinutes must not be empty.");
        }
    }
}
