using System.Text.Json.Serialization;

namespace SouqSharm.Api.Shared.Errors;

/// <summary>The single error shape returned by the API (docs/build/05-error-catalog.md, section 3).</summary>
public sealed record ErrorResponse(
    int Status,
    string Code,
    string Title,
    string Message,
    string TraceId,
    DateTimeOffset Timestamp,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    IReadOnlyList<FieldErrorResponse>? Errors);

/// <summary>One entry of <see cref="ErrorResponse.Errors"/> (validation only).</summary>
public sealed record FieldErrorResponse(string? Field, string Code, string Message);
