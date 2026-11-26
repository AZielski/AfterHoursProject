using Zaliczenie.Contracts;

namespace Zaliczenie.ApiService.Services.Interfaces;

public interface IDashboardService
{
    Task<DashboardStatsDto> GetStats(int hours, CancellationToken ct);
}
