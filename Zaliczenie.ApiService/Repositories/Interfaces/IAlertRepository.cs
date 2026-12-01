using Zaliczenie.ApiService.Data.Entities;
using Zaliczenie.Contracts;

namespace Zaliczenie.ApiService.Repositories.Interfaces;

public interface IAlertRepository
{
    Task Add(Alert alert, CancellationToken cancellationToken);
    Task<Alert?> GetById(long alertId, CancellationToken cancellationToken);
    Task<int> GetOngoingCount(CancellationToken cancellationToken);
    Task<IEnumerable<Alert>> GetOpen(CancellationToken cancellationToken);
    Task<int> GetUnpickedCount(CancellationToken cancellationToken);
    Task SaveChangesAsync(CancellationToken cancellationToken);
    Task<AlertDto?> GetDto(long alertId, CancellationToken cancellationToken);
    Task<List<AlertDto>> GetDtos(bool openOnly, CancellationToken cancellationToken);
}
