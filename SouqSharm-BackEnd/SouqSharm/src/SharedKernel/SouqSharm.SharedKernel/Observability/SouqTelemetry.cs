using System.Diagnostics;
using System.Diagnostics.Metrics;

namespace SouqSharm.SharedKernel.Observability;

/// <summary>
/// The application's own traces and metrics (BCL only; the host exports them with OpenTelemetry).
/// Names follow OpenTelemetry conventions: lower-case, dot-separated, unit in the instrument.
/// </summary>
public static class SouqTelemetry
{
    public const string Name = "SouqSharm";

    public static readonly ActivitySource ActivitySource = new(Name);

    public static readonly Meter Meter = new(Name);

    /// <summary>Calls to external providers. Tags: provider, channel, outcome (success | failure | exception).</summary>
    public static readonly Counter<long> ProviderCalls = Meter.CreateCounter<long>("souqsharm.provider.calls", description: "Calls to external providers.");

    public static readonly Histogram<double> ProviderCallDuration =
        Meter.CreateHistogram<double>("souqsharm.provider.call.duration", unit: "ms", description: "Duration of calls to external providers.");

    /// <summary>Sign-in attempts. Tag: outcome (succeeded | failed | locked_out).</summary>
    public static readonly Counter<long> Logins = Meter.CreateCounter<long>("souqsharm.auth.logins", description: "Sign-in attempts.");
}
