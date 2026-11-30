using Zaliczenie.ApiService.Data.Entities;

namespace Zaliczenie.ApiService.Repositories.Interfaces;

public interface ITrackedObjectsRepository
{
    Task<int> GetActiveCount(CancellationToken cancellationToken);

    Task<List<TrackedObject>> GetRecentlySeen(DateTime since, CancellationToken cancellationToken);
}
