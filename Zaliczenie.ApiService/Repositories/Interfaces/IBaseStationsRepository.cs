using Zaliczenie.Contracts;

namespace Zaliczenie.ApiService.Repositories.Interfaces;

public interface IBaseStationsRepository
{
    Task<List<StationDto>> GetBaseStations(CancellationToken cancellationToken);
}
