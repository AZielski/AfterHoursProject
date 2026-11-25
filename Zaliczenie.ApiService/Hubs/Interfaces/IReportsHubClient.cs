using Zaliczenie.Contracts;

namespace Zaliczenie.ApiService.Hubs.Interfaces;

public interface IReportsHubClient
{
    Task ReportCreated(PanelReportDto report);
    Task ReportStatusChanged(ReportStatusChangedEvent change);
}
