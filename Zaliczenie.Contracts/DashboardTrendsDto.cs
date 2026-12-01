namespace Zaliczenie.Contracts;

/// <summary>
/// Analytics over the last <see cref="Hours"/> hours. Cached for a short time, so it may lag
/// behind the database; <see cref="GeneratedAtUtc"/> says when it was computed.
/// </summary>
public sealed record DashboardTrendsDto(
    int Hours,
    DateTime GeneratedAtUtc,
    double? MedianDecisionMinutes,
    IReadOnlyList<TimeBucketDto> ReportsOverTime,
    IReadOnlyList<CountByKeyDto> ReportsByStatus,
    IReadOnlyList<int> ThreatLevelCounts,
    int AiAgreed,
    int AiTotal
);
