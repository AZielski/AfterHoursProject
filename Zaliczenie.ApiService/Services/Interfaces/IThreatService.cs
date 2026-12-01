using Zaliczenie.ApiService.Enums;
using Zaliczenie.Contracts;

namespace Zaliczenie.ApiService.Services.Interfaces;

public interface IThreatService
{
    Task<(ThreatOutcome Outcome, string? Error)> AcknowledgeAlert(
        long id,
        CancellationToken cancellationToken
    );
    Task<List<AlertDto>> GetAlerts(bool? openOnly, CancellationToken cancellationToken);
    Task<List<ClassificationDto>> GetClassifications(
        long reportId,
        CancellationToken cancellationToken
    );
    Task<(ThreatOutcome Outcome, string? Error)> Resolve(
        long id,
        ResolveAlertRequest request,
        CancellationToken cancellationToken
    );
    Task<(ThreatOutcome Outcome, ClassificationDto? Result, string? Error)> SetClassification(
        long reportId,
        ClassifyReportRequest request,
        CancellationToken cancellationToken
    );
    Task RunAiAssessmentAsync(long reportId, CancellationToken cancellationToken);
    Task RunTrackAssessmentAsync(long trackId, CancellationToken cancellationToken);
}
