using Zaliczenie.Contracts;

namespace Zaliczenie.ApiService.Hubs.Interfaces;

public interface IReportsHubClient
{
    Task ReportCreated(PanelReportDto report);
    Task ReportStatusChanged(ReportStatusChangedEvent change);
    Task ReportUpdated(PanelReportDto report);
    Task AlertRaised(AlertDto alert);
    Task AlertUpdated(AlertDto alert);
    Task DeviceStatusChanged(IotDeviceDto device);
    Task TrackUpdated(TrackDto track);
    Task ClassificationReviewed(long classificationId);
}
