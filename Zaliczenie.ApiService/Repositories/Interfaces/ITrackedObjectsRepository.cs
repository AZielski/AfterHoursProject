using Zaliczenie.ApiService.Data.Entities;
using Zaliczenie.Contracts;

namespace Zaliczenie.ApiService.Repositories.Interfaces;

public interface ITrackedObjectsRepository
{
    Task<int> GetActiveCount(CancellationToken cancellationToken);
    Task<TrackedObject> GetById(long trackId, CancellationToken cancellationToken);
    Task<List<TrackDto>> GetRecentlySeen(DateTime since, CancellationToken cancellationToken);
    Task SaveChangesAsync(CancellationToken cancellationToken);
}
