using Zaliczenie.ApiService.Dto;

namespace Zaliczenie.ApiService.Repositories.Interfaces;

public interface IDeviceHealthReportsRepository
{
    Task<IEnumerable<DeviceHealthDataDto>> GetHealthData(
        int id,
        int take,
        CancellationToken cancellationToken
    );
}
