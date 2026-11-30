using Microsoft.EntityFrameworkCore;
using Zaliczenie.ApiService.Data;
using Zaliczenie.ApiService.Data.Entities;
using Zaliczenie.ApiService.Dto;
using Zaliczenie.ApiService.Repositories.Interfaces;

namespace Zaliczenie.ApiService.Repositories;

public class DeviceHealthReportsRepository(AppDbContext ctx)
    : RepositoryBase<DeviceHealthReport>(ctx),
        IDeviceHealthReportsRepository
{
    public async Task<IEnumerable<DeviceHealthDataDto>> GetHealthData(
        int id,
        int take,
        CancellationToken cancellationToken
    )
    {
        return await Table
            .Where(h => h.DeviceId == id)
            .OrderByDescending(h => h.TestedAt)
            .Take(Math.Clamp(take, 1, 200))
            .Select(h => new DeviceHealthDataDto(
                h.TestedAt,
                h.Status,
                h.PowerOk,
                h.TemperatureC,
                h.LatencyMs,
                h.ErrorCode,
                h.Details
            ))
            .ToListAsync(cancellationToken);
    }
}
