using Microsoft.EntityFrameworkCore;
using Zaliczenie.ApiService.Data;
using Zaliczenie.ApiService.Data.Entities;
using Zaliczenie.ApiService.Repositories.Interfaces;

namespace Zaliczenie.ApiService.Repositories;

public class IotDevicesRepository(AppDbContext ctx)
    : RepositoryBase<IotDevice>(ctx),
        IIotDevicesRepository
{
    public async Task<List<IotDevice>> GetIotDevices(CancellationToken cancellationToken)
    {
        // IotService reads BaseStation and the latest health report, so both must be loaded.
        return await Table
            .AsNoTracking()
            .Include(d => d.BaseStation)
            .Include(d => d.HealthReports.OrderByDescending(h => h.TestedAt).Take(1))
            .OrderBy(d => d.BaseStation.Code)
            .ThenBy(d => d.SerialNumber)
            .ToListAsync(cancellationToken);
    }

    public async Task<List<IotDevice>> GetDevices(CancellationToken cancellationToken)
    {
        return await Table
            .OrderBy(x => x.BaseStation.Code)
            .ThenBy(d => d.SerialNumber)
            .ToListAsync(cancellationToken);
    }
}
