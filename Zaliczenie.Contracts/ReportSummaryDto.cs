namespace Zaliczenie.Contracts;

public sealed record ReportSummaryDto(
    long Id,
    DateTime ReportedAtUtc,
    string Status,
    double Latitude,
    double Longitude,
    string? Description
);
