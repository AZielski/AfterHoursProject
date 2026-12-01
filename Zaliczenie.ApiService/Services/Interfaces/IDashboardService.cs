using Zaliczenie.Contracts;

namespace Zaliczenie.ApiService.Services.Interfaces;

public interface IDashboardService
{
    /// <summary>Operational counters, always current (no cache).</summary>
    Task<DashboardLiveDto> GetLive(CancellationToken ct);

    /// <summary>Analytics over the last <paramref name="hours"/> hours; served from cache when fresh.</summary>
    Task<DashboardTrendsDto> GetTrends(int hours, CancellationToken ct);
}
