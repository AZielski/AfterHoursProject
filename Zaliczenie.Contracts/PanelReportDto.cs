namespace Zaliczenie.Contracts;

public sealed record PanelReportDto(
    long Id,
    DateTime ReportedAtUtc,
    DateTime ReceivedAtUtc,
    string Status,
    double Latitude,
    double Longitude,
    double? GpsAccuracyMeters,
    string? Description,
    string? ReporterName,
    int MediaCount,
    IReadOnlyList<string> AllowedNextStatuses,
    IReadOnlyList<MediaInfoDto> Media,
    int? ThreatLevel,
    string? ThreatSource
);
