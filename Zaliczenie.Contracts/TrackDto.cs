namespace Zaliczenie.Contracts;

public sealed record TrackDto(
    long Id,
    string Status,
    string? ObjectType,
    int? ThreatLevel,
    DateTime FirstSeenAtUtc,
    DateTime LastSeenAtUtc,
    double Latitude,
    double Longitude,
    double? AltitudeM,
    double? SpeedMps,
    double? HeadingDeg,
    int PointCount,
    IReadOnlyList<string> StationCodes,
    IReadOnlyList<double[]> Path
);
