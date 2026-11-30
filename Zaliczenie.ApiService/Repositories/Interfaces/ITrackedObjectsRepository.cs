using Zaliczenie.Contracts;

namespace Zaliczenie.ApiService.Repositories.Interfaces;

public interface ITrackedObjectsRepository
{
    Task<int> GetActiveCount(CancellationToken cancellationToken);

    /// <summary>Up to 50 tracks seen since <paramref name="since"/>, newest first; tracks without points are skipped.</summary>
    Task<List<TrackDto>> GetRecentlySeen(DateTime since, CancellationToken cancellationToken);
}
