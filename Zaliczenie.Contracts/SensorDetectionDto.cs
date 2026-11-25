namespace Zaliczenie.Contracts;

public sealed record SensorDetectionDto(
    DateTime DetectedAtUtc,
    double? Latitude,
    double? Longitude,
    double? AltitudeM,
    double? DistanceM,
    double? BearingDeg,
    double? SpeedMps,
    double Confidence,
    string? Label
);
