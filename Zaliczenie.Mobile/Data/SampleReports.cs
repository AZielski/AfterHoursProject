using Zaliczenie.Mobile.Models;
using Zaliczenie.Mobile.Models.Enums;

namespace Zaliczenie.Mobile.Data;

public static class SampleReports
{
    public static IReadOnlyList<ReportListItem> All { get; } =
    [
        new()
        {
            Id = 3,
            ReportedAtUtc = DateTime.UtcNow.AddMinutes(-20),
            Status = ReportStatus.UnderReview,
            Latitude = 52.22977,
            Longitude = 21.01178,
            Description = "Dron nad blokiem, brzęczy",
        },
        new()
        {
            Id = 2,
            ReportedAtUtc = DateTime.UtcNow.AddDays(-1),
            Status = ReportStatus.Confirmed,
            Latitude = 52.23510,
            Longitude = 21.00820,
        },
        new()
        {
            Id = 1,
            ReportedAtUtc = DateTime.UtcNow.AddDays(-5),
            Status = ReportStatus.Rejected,
            Latitude = 52.24120,
            Longitude = 21.02010,
            Description = "Chyba ptak",
        },
    ];
}
