namespace Zaliczenie.Contracts;

public sealed record DeviceHealth(
    DateTime TestedAtUtc,
    string Status,
    bool PowerOk,
    double? TemperatureC,
    int? LatencyMs,
    string? ErrorCode,
    string? Details
);
