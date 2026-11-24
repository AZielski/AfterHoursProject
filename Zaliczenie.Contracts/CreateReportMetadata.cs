namespace Zaliczenie.Contracts;

public sealed record CreateReportMetadata(
    Guid ClientReportId,
    DateTime CapturedAtUtc,
    double Latitude,
    double Longitude,
    double? GpsAccuracyMeters,
    double? AltitudeMeters,
    DateTime LocationTimestampUtc,
    bool LocationFromMockProvider,
    string? Description,
    string MediaSha256,
    double? MediaDurationSeconds,
    string? DeviceModel,
    string? AppVersion
);
