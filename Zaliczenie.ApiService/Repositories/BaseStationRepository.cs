using Microsoft.EntityFrameworkCore;
using Zaliczenie.ApiService.Data;
using Zaliczenie.ApiService.Data.Entities;
using Zaliczenie.ApiService.Enums;
using Zaliczenie.ApiService.Repositories.Interfaces;
using Zaliczenie.Contracts;

namespace Zaliczenie.ApiService.Repositories;

public class BaseStationRepository(AppDbContext ctx)
    : RepositoryBase<BaseStation>(ctx),
        IBaseStationsRepository
{
    public async Task<List<StationDto>> GetBaseStations(CancellationToken cancellationToken)
    {
        return await Table
            .OrderBy(s => s.Code)
            .Select(s => new StationDto(
                s.Code,
                s.Name,
                s.Latitude,
                s.Longitude,
                s.Devices.Count,
                s.Devices.Count(d => d.Status == DeviceStatus.Online)
            ))
            .ToListAsync(cancellationToken);
    }
}
