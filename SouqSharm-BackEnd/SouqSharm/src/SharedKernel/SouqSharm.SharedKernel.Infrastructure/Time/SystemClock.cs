using SouqSharm.SharedKernel.Abstractions;

namespace SouqSharm.SharedKernel.Infrastructure.Time;

/// <summary><see cref="IClock"/> over the registered <see cref="TimeProvider"/> (System in production, fake in tests).</summary>
public sealed class SystemClock(TimeProvider timeProvider) : IClock
{
    public DateTimeOffset UtcNow => timeProvider.GetUtcNow();
}
