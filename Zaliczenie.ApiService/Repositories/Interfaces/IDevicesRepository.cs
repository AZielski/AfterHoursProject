namespace Zaliczenie.ApiService.Repositories.Interfaces;

public interface IDevicesRepository
{
    Task<int> GetTotalDevices(CancellationToken cancellationToken);
    Task<int> GetOnlineDevices(CancellationToken cancellationToken);
}
