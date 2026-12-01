namespace Zaliczenie.Contracts;

/// <summary>
/// Operational counters for the panel dashboard. Always read straight from the database,
/// never cached: they drive the operator's next action.
/// </summary>
public sealed record DashboardLiveDto(
    int OpenAlerts,
    int UnacknowledgedAlerts,
    int PendingReports,
    int ActiveTracks,
    int DevicesOnline,
    int DevicesTotal
);
