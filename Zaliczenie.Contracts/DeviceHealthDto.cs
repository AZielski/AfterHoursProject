namespace Zaliczenie.Contracts;

public sealed record DeviceHealthDto(
    DateTime TestedAtUtc,
    string Status,
    bool? PowerOk,
    double? TemperatureC,
    int? LatencyMs,
    string? ErrorCode,
    string? Details
);
