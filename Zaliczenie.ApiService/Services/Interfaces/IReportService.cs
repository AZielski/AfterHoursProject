using Zaliczenie.ApiService.Auth;
using Zaliczenie.ApiService.Enums;
using Zaliczenie.Contracts;

namespace Zaliczenie.ApiService.Services.Interfaces;

public interface IReportService
{
    Task<IEnumerable<ReportSummaryDto>> GetMine(
        CurrentUserService currentUser,
        CancellationToken cancellationToken
    );
    Task<ReportDetailsDto?> GetDetails(
        long id,
        CurrentUserService currentUser,
        CancellationToken cancellationToken
    );
    Task<(Stream stream, string mimeType)?> GetMedia(
        long id,
        long mediaId,
        CurrentUserService currentUser,
        CancellationToken cancellationToken
    );
    Task<IEnumerable<PanelReportDto>> GetPanelReport(int take, CancellationToken cancellationToken);
    Task<(CreateReportResponse? data, ReportServiceResultStatus reason)> TryCreateReport(
        string metadata,
        IFormFile file,
        CurrentUserService currentUser,
        CancellationToken cancellationToken
    );
    Task<ReportServiceResultStatus> ChangeStatus(
        long id,
        ChangeReportStatusRequest request,
        CurrentUserService currentUser,
        CancellationToken cancellationToken
    );
}
