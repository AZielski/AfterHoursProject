using Microsoft.EntityFrameworkCore;
using Zaliczenie.ApiService.Data;
using Zaliczenie.ApiService.Data.Entities;
using Zaliczenie.ApiService.Enums;
using Zaliczenie.ApiService.Repositories.Interfaces;

namespace Zaliczenie.ApiService.Repositories;

public class DevicesRepository(AppDbContext ctx)
    : RepositoryBase<IotDevice>(ctx),
        IDevicesRepository
{
    public async Task<int> GetTotalDevices(CancellationToken cancellationToken)
    {
        return await Table.CountAsync(cancellationToken);
    }

    public async Task<int> GetOnlineDevices(CancellationToken cancellationToken)
    {
        return await Table.CountAsync(d => d.Status == DeviceStatus.Online, cancellationToken);
    }
}
