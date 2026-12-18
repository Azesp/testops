using System;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Azesp.TestOps;

/// <summary>
/// Serializes <see cref="RunReport"/> as redaction-safe JSON.
/// Response body content is never included; only structural assertion metadata is serialized.
/// </summary>
public static class RunReportSerializer
{
    private static readonly JsonSerializerOptions Options = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) }
    };

    public static string Serialize(RunReport report)
    {
        ArgumentNullException.ThrowIfNull(report);
        return JsonSerializer.Serialize(report, Options);
    }

    public static RunReport Deserialize(string json)
    {
        ArgumentNullException.ThrowIfNull(json);
        return JsonSerializer.Deserialize<RunReport>(json, Options)
            ?? throw new InvalidOperationException("Deserialized report was null.");
    }
}
