using Zaliczenie.ApiService.Enums;

namespace Zaliczenie.ApiService.Data.Entities;

public class Report
{
    public long Id { get; set; }
    public Guid ReporterId { get; set; }
    public User Reporter { get; set; } = null!;
    public long? IncidentId { get; set; }
    public Incident? Incident { get; set; }
    public DateTime ReportedAt { get; set; }
    public DateTime ReceivedAt { get; set; }
    public double Latitude { get; set; }
    public double Longitude { get; set; }
    public float? GpsAccuracyM { get; set; }
    public float? DeviceHeadingDeg { get; set; }
    public string? Description { get; set; }
    public ReportStatus Status { get; set; } = ReportStatus.New;
    public string? DeviceInfo { get; set; }
    public List<ReportStatusHistory> StatusHistory { get; set; } = [];
    public List<MediaFile> MediaFiles { get; set; } = [];
    public Guid? ClientReportId { get; set; }
}
