using Zaliczenie.ApiService.Data.Entities;

namespace Zaliczenie.ApiService.Repositories.Interfaces;

public interface IClassificationRepository
{
    Task<Classification?> GetForPanelReport(long reportId, CancellationToken cancellationToken);
    Task<IEnumerable<Classification>> GetForReportId(
        List<long> enumerable,
        CancellationToken cancellationToken
    );
}
