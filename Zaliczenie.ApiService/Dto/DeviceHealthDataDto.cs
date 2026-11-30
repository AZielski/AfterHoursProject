using System.Text.Json;
using Zaliczenie.ApiService.Enums;
using Zaliczenie.Contracts;

namespace Zaliczenie.ApiService.Dto;

public record DeviceHealthDataDto(
    DateTime TestedAt,
    HealthStatus Status,
    bool? PowerOk,
    float? TemperatureC,
    int? LatencyMs,
    string? ErrorCode,
    string? Details
)
{
    public static DeviceHealthDto ToDeviceHealth(DeviceHealthDataDto data)
    {
        return new DeviceHealthDto(
            data.TestedAt,
            data.Status.ToString(),
            data.PowerOk,
            data.TemperatureC,
            data.LatencyMs,
            data.ErrorCode,
            ReadMessage(data.Details)
        );
    }

    private static string? ReadMessage(string? json)
    {
        if (string.IsNullOrEmpty(json))
        {
            return null;
        }

        try
        {
            using var doc = JsonDocument.Parse(json);
            return doc.RootElement.TryGetProperty("message", out var m) ? m.GetString() : json;
        }
        catch (JsonException)
        {
            return json;
        }
    }
}
