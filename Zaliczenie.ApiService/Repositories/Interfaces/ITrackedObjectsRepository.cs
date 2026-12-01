using Zaliczenie.ApiService.Data.Entities;

namespace Zaliczenie.ApiService.Repositories.Interfaces;

public interface ITrackedObjectsRepository
{
    Task<int> GetActiveCount(CancellationToken cancellationToken);
    Task<TrackedObject> GetById(long trackId, CancellationToken cancellationToken);
    Task<List<TrackedObject>> GetRecentlySeen(DateTime since, CancellationToken cancellationToken);
    Task SaveChangesAsync(CancellationToken cancellationToken);
    Task<IEnumerable<TrackedObject>> GetActiveWithinTreshold(
        DateTime treshold,
        CancellationToken cancellationToken
    );

    /// <summary>Active tracks last seen at or after <paramref name="since"/>, with their points loaded.</summary>
    Task<List<TrackedObject>> GetActiveSeenSince(
        DateTime since,
        CancellationToken cancellationToken
    );
    Task Add(IEnumerable<TrackedObject> data, CancellationToken cancellationToken);
    Task Add(TrackedObject data, CancellationToken cancellationToken);
}
