using Zaliczenie.ApiService.Data;
using Zaliczenie.ApiService.Data.Entities;
using Zaliczenie.ApiService.Repositories.Interfaces;

namespace Zaliczenie.ApiService.Repositories;

public class ReportStatusHistoryRepository(AppDbContext ctx)
    : RepositoryBase<ReportStatusHistory>(ctx),
        IReportStatusHistoryRepository
{
    Task IReportStatusHistoryRepository.Add(
        ReportStatusHistory status,
        CancellationToken cancellationToken
    )
    {
        return Add(status, cancellationToken);
    }
}
