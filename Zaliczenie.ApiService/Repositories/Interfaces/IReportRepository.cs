using Zaliczenie.ApiService.Data.Entities;
using Zaliczenie.ApiService.Dto;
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
    Task<int> GetPendingCount(CancellationToken cancellationToken);
    Task<List<PerHourReportsDto>> GetPerHourReports(
        DateTime from,
        CancellationToken cancellationToken
    );
    Task<IEnumerable<ByStatusReportsDto>> GetByStatus(CancellationToken cancellationToken);
    Task<List<double>> GetDecisionTimeInMinutes(DateTime from, CancellationToken cancellationToken);
    Task<bool> Any(long reportId, CancellationToken cancellationToken);
}
