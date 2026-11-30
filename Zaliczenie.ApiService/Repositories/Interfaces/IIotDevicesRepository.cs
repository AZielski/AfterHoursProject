using Zaliczenie.ApiService.Data.Entities;

namespace Zaliczenie.ApiService.Repositories.Interfaces;

public interface IIotDevicesRepository
{
    Task<List<IotDevice>> GetIotDevices(CancellationToken cancellationToken);
    Task<List<IotDevice>> GetDevices(CancellationToken cancellationToken);
}
