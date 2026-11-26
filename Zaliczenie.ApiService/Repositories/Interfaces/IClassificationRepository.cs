using Zaliczenie.ApiService.Data.Entities;
using Zaliczenie.ApiService.Dto;

namespace Zaliczenie.ApiService.Repositories.Interfaces;

public interface IClassificationRepository
{
    Task<Classification?> GetForPanelReport(long reportId, CancellationToken cancellationToken);
    Task<IEnumerable<Classification>> GetForReportId(
        List<long> enumerable,
        CancellationToken cancellationToken
    );
    Task<List<ClassificationLevelsDto>> GetLevels(
        DateTime from,
        CancellationToken cancellationToken
    );
    Task<(int Total, int Agreed)> GetAiAgreement(DateTime from, CancellationToken cancellationToken);
}
