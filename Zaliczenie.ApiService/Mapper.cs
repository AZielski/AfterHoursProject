using Zaliczenie.ApiService.Data;
using Zaliczenie.ApiService.Data.Entities;
using Zaliczenie.ApiService.Dto;
using Zaliczenie.ApiService.Repositories.Interfaces;
using Zaliczenie.Contracts;

namespace Zaliczenie.ApiService;

public static class Mapper
{
    public static TrackDto ToTrackDto(this TrackedObject tracked)
    {
        var stations = tracked
            .TrackPoints.Where(p => p.Detection != null)
            .Select(p => p.Detection!.Device.BaseStation.Code)
            .Distinct()
            .ToList();

        var points = tracked
            .TrackPoints.OrderBy(p => p.ObservedAt)
            .Select(p => new
            {
                p.Latitude,
                p.Longitude,
                p.AltitudeM,
                p.SpeedMps,
                p.HeadingDeg,
            })
            .ToList();

        var last = points[^1];

        return new TrackDto(
            tracked.Id,
            tracked.Status.ToString(),
            tracked.ObjectType,
            tracked.CurrentThreatLevel,
            tracked.FirstSeenAt,
            tracked.LastSeenAt,
            last.Latitude,
            last.Longitude,
            last.AltitudeM,
            last.SpeedMps,
            last.HeadingDeg,
            points.Count,
            stations,
            points.Select(p => new[] { p.Latitude, p.Longitude }).ToList()
        );
    }

    public static List<TrackDto> ToTrackDto(this List<TrackedObject> tracked)
    {
        return [.. tracked.Select(t => t.ToTrackDto())];
    }

    private const string NoPesel = "—";

    public static AdminUserDto ToAdmin(
        this User user,
        IReadOnlyDictionary<string, HashSet<string>> members
    )
    {
        return new AdminUserDto(
            user.Id,
            user.ExternalSubject,
            user.DisplayName ?? user.Email ?? user.ExternalSubject,
            user.Email,
            NoPesel,
            user.IsActive,
            user.CreatedAt,
            user.LastLoginAt,
            [.. AppRoles.Manageable.Where(r => members[r].Contains(user.ExternalSubject))]
        );
    }

    public static List<AdminUserDto> ToAdmin(
        this List<User> user,
        IReadOnlyDictionary<string, HashSet<string>> members
    )
    {
        return [.. user.Select(u => u.ToAdmin(members))];
    }

    public static ClassificationQueueItemDto ToQueueItemDto(this ClassificationQueueRow row)
    {
        return new ClassificationQueueItemDto(
            row.Id,
            row.ReportId is not null ? "report" : "track",
            row.ReportId,
            row.TrackedObjectId,
            row.AiLevel,
            row.AiConfidence,
            string.IsNullOrWhiteSpace(row.AiJustification) ? [] : [row.AiJustification],
            row.ReportDescription,
            row.ThumbnailMediaId,
            row.CreatedAt,
            row.OfficerLevel,
            row.OfficerJustification,
            row.OfficerName,
            row.ReviewedAt
        );
    }

    public static List<ClassificationQueueItemDto> ToQueueItemDto(
        this List<ClassificationQueueRow> rows
    )
    {
        return [.. rows.Select(r => r.ToQueueItemDto())];
    }

    public static async Task<PanelReportDto> ToPanelReportDto(
        this Report report,
        IClassificationRepository classificationRepository,
        CancellationToken cancellationToken
    )
    {
        IEnumerable<Classification> classifications = await classificationRepository.GetForReportId(
            [report.Id],
            cancellationToken
        );

        return new PanelReportDto(
            report.Id,
            report.ReportedAt,
            report.ReceivedAt,
            report.Status.ToString(),
            report.Latitude,
            report.Longitude,
            report.GpsAccuracyM,
            report.Description,
            report.Reporter.DisplayName,
            report.MediaFiles.Count,
            [
                .. ReportStatusTransitions
                    .AllowedFrom(report.Status)
                    .Select(status => status.ToString()),
            ],
            [
                .. report
                    .MediaFiles.OrderBy(m => m.Id)
                    .Select(media => new MediaInfoDto(
                        media.Id,
                        media.MediaType.ToString(),
                        media.MimeType,
                        media.SizeBytes,
                        media.DurationS
                    )),
            ],
            report.Incident?.ThreatLevel,
            classifications
                .FirstOrDefault(classification => classification.ReportId == report.Id)
                ?.Source.ToString()
        );
    }

    public static async Task<List<PanelReportDto>> ToPanelReportDto(
        this IEnumerable<Report> reports,
        IClassificationRepository classificationRepository,
        CancellationToken cancellationToken
    )
    {
        List<PanelReportDto> result = [];

        foreach (var item in reports)
        {
            result.Add(await item.ToPanelReportDto(classificationRepository, cancellationToken));
        }

        return result;
    }

    public static IotDeviceDto ToDeviceDto(this IotDevice device)
    {
        return new IotDeviceDto(
            device.Id,
            device.BaseStation.Code,
            device.BaseStation.Name,
            device.DeviceType.ToString(),
            device.SerialNumber,
            device.Model,
            device.DriverName,
            device.DriverVersion,
            device.Status.ToString(),
            device.LastSeenAt,
            device
                .HealthReports.OrderByDescending(h => h.TestedAt)
                .Select(h => h.ErrorCode)
                .FirstOrDefault(),
            device
                .HealthReports.OrderByDescending(h => h.TestedAt)
                .Select(h => (double?)h.TemperatureC)
                .FirstOrDefault(),
            device.BaseStation.Latitude,
            device.BaseStation.Longitude
        );
    }

    public static IEnumerable<IotDeviceDto> ToDeviceDto(this IEnumerable<IotDevice> devices)
    {
        return devices.Select(d => d.ToDeviceDto());
    }
}
