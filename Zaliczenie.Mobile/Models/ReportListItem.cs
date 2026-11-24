using Zaliczenie.Mobile.Models.Enums;

namespace Zaliczenie.Mobile.Models;

public class ReportListItem
{
    public long Id { get; init; }
    public DateTime ReportedAtUtc { get; init; }
    public ReportStatus Status { get; init; }
    public double Latitude { get; init; }
    public double Longitude { get; init; }
    public string? Description { get; init; }
    public string StatusText => Status.ToPolish();
    public Color StatusColor => Status.ToColor();
    public string ReportedAtText => ReportedAtUtc.ToLocalTime().ToString("dd.MM.yyyy HH:mm");
    public string LocationText => $"{Latitude:F5}, {Longitude:F5}";
}
