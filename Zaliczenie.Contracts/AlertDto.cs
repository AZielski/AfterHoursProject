namespace Zaliczenie.Contracts;

public sealed record AlertDto(
    long Id,
    long? ReportId,
    int ThreatLevel,
    string Status,
    DateTime CreatedAtUtc,
    string Source,
    string? AcknowledgedBy,
    double? Latitude,
    double? Longitude,
    long? TrackedObjectId
);
