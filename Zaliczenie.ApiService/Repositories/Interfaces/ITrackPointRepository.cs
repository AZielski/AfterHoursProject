using Zaliczenie.ApiService.Data.Entities;

namespace Zaliczenie.ApiService.Repositories.Interfaces;

public interface ITrackPointRepository
{
    Task<int> CountTrackPointsForId(long id, CancellationToken cancellationToken);
    Task Add(TrackPoint trackPoint, CancellationToken cancellationToken);
}
