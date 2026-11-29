namespace SouqSharm.SharedKernel.Abstractions;

/// <summary>
/// The application's clock. Handlers and services ask it for "now" instead of calling DateTime/DateTimeOffset directly,
/// so time is testable and comes from one source. Backed by .NET's <see cref="TimeProvider"/>
/// (SharedKernel.Infrastructure SystemClock): replacing TimeProvider in tests moves this clock and the audit interceptors together.
/// </summary>
public interface IClock
{
    /// <summary>Current instant, always UTC (offset 0).</summary>
    DateTimeOffset UtcNow { get; }

    /// <summary>Today's date in UTC.</summary>
    DateOnly TodayUtc => DateOnly.FromDateTime(UtcNow.UtcDateTime);
}
