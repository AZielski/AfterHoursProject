namespace Zaliczenie.Contracts;

public sealed record ReportDetailsDto(
    long Id,
    DateTime ReportedAtUtc,
    DateTime ReceivedAtUtc,
    string Status,
    double Latitude,
    double Longitude,
    double? GpsAccuracyMeters,
    string? Description,
    IReadOnlyList<StatusHistoryEntryDto> History,
    IReadOnlyList<MediaInfoDto> Media
);
