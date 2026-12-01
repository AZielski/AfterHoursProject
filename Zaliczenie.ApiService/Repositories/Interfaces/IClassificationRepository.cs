using Zaliczenie.ApiService.Data.Entities;
using Zaliczenie.ApiService.Dto;
using Zaliczenie.Contracts;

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
    Task<(int Total, int Agreed)> GetAiAgreement(
        DateTime from,
        CancellationToken cancellationToken
    );
    Task<List<ClassificationQueueRow>> GetQueue(
        bool reviewed,
        string? source,
        int take,
        CancellationToken cancellationToken
    );
    Task<Classification?> GetAiById(long id, CancellationToken cancellationToken);
    Task<bool> TryAddOfficerReview(Classification review, CancellationToken cancellationToken);
    Task<List<ClassificationDto>> TrackClassifications(
        long trackId,
        CancellationToken cancellationToken
    );
    Task<bool> AnyAsync(long? reportId, long aiId, CancellationToken cancellationToken);
    Task Add(Classification classification, CancellationToken cancellationToken);
    Task<List<ClassificationDto>> ReportClassifications(
        long reportId,
        CancellationToken cancellationToken
    );
}
