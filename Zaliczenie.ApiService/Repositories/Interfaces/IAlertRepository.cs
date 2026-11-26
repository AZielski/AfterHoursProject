namespace Zaliczenie.ApiService.Repositories.Interfaces;

public interface IAlertRepository
{
    Task<int> GetOngoingCount(CancellationToken cancellationToken);
    Task<int> GetUnpickedCount(CancellationToken cancellationToken);
}
