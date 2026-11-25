namespace Zaliczenie.Contracts;

public sealed record DeviceTelemetry(
    string DeviceType,
    DateTime StartedAtUtc,
    DateTime EndedAtUtc,
    string? PayloadBase64,
    string? PayloadContentType,
    IReadOnlyList<SensorDetectionDto> Detections
);
