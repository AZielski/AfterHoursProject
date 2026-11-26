namespace Zaliczenie.ApiService.Repositories.Interfaces;

public interface ITrackedObjectsRepository
{
    Task<int> GetActiveCount(CancellationToken cancellationToken);
}
