namespace SouqSharm.Api.Shared.Observability;

/// <summary>Configuration section "Observability". Empty URLs = console logs only, no export (the API still runs).</summary>
public sealed class ObservabilityOptions
{
    public const string SectionName = "Observability";

    /// <summary>Name on every log line, trace and metric.</summary>
    public string ServiceName { get; set; } = "SouqSharm.Api";

    public SeqSettings Seq { get; set; } = new();

    public OtlpSettings Otlp { get; set; } = new();
}

public sealed class SeqSettings
{
    /// <summary>e.g. http://localhost:5341 (docker-compose). Logs are sent here.</summary>
    public string? Url { get; set; }

    /// <summary>From the secret store in production; never in appsettings.</summary>
    public string? ApiKey { get; set; }
}

public sealed class OtlpSettings
{
    /// <summary>OTLP/HTTP traces endpoint, e.g. http://localhost:5341/ingest/otlp/v1/traces (Seq).</summary>
    public string? TracesEndpoint { get; set; }

    /// <summary>OTLP/HTTP metrics endpoint (Prometheus/Grafana/any OTLP backend). Empty = metrics are collected but not exported.</summary>
    public string? MetricsEndpoint { get; set; }

    /// <summary>Extra headers, "key1=value1,key2=value2" (e.g. X-Seq-ApiKey=…). Secret store in production.</summary>
    public string? Headers { get; set; }
}
