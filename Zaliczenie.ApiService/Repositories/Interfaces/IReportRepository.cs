using Zaliczenie.ApiService.Data.Entities;
using Zaliczenie.Contracts;

namespace Zaliczenie.ApiService.Repositories.Interfaces;

public interface IReportRepository
{
    public Task<IEnumerable<ReportSummaryDto>> GetMine(
        Guid myId,
        CancellationToken cancellationToken
    );
    Task<ReportDetailsDto?> GetDetails(
        long reportId,
        Guid myId,
        CancellationToken cancellationToken
    );
    Task<IEnumerable<Report>> GetForPanel(int take);
    Task<Report> Add(Report toAdd);
    Task<Report?> GetDuplicate(Guid id, Guid clientReportId, CancellationToken cancellationToken);
    Task<Report?> GetById(long id, CancellationToken cancellationToken);
}
