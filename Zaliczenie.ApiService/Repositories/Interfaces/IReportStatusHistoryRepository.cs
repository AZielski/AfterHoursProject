using Zaliczenie.ApiService.Data.Entities;

namespace Zaliczenie.ApiService.Repositories.Interfaces;

public interface IReportStatusHistoryRepository
{
    Task Add(ReportStatusHistory status, CancellationToken cancellationToken);
}
