using Zaliczenie.ApiService.Data.Entities;
using Zaliczenie.Contracts;

namespace Zaliczenie.ApiService.Services.Interfaces;

public interface IThreatService
{
    Task<string?> AcknowledgeAlert(long id, CancellationToken cancellationToken);
    Task<List<AlertDto>> GetAlerts(bool? openOnly, CancellationToken cancellationToken);
    Task<List<ClassificationDto>> GetClassifications(long id, CancellationToken cancellationToken);
    Task<string?> Resolve(
        long id,
        ResolveAlertRequest request,
        CancellationToken cancellationToken
    );
    Task<(ClassificationDto?, string message)> SetClassification(
        long id,
        ClassifyReportRequest request,
        CancellationToken cancellationToken
    );
}
