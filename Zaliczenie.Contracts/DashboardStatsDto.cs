namespace Zaliczenie.Contracts;

public sealed record DashboardStatsDto(
    int OpenAlerts,
    int UnacknowledgedAlerts,
    int PendingReports,
    int ActiveTracks,
    int DevicesOnline,
    int DevicesTotal,
    double? MedianDecisionMinutes,
    IReadOnlyList<TimeBucketDto> ReportsOverTime,
    IReadOnlyList<CountByKeyDto> ReportsByStatus,
    int[] ThreatLevelCounts,
    int AiAgreed,
    int AiTotal
);
