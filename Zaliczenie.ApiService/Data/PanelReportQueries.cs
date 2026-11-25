using Microsoft.EntityFrameworkCore;
using Zaliczenie.ApiService.Data.Entities;
using Zaliczenie.ApiService.Enums;
using Zaliczenie.Contracts;

namespace Zaliczenie.ApiService.Data;

public static class PanelReportQueries
{
    public static async Task<List<PanelReportDto>> LoadAsync(
        AppDbContext db,
        IQueryable<Report> query,
        CancellationToken cancellationToken
    )
    {
        var rows = await query
            .Select(r => new
            {
                r.Id,
                r.ReportedAt,
                r.ReceivedAt,
                r.Status,
                r.Latitude,
                r.Longitude,
                r.GpsAccuracyM,
                r.Description,
                ReporterName = r.Reporter.DisplayName,
                Media = r
                    .MediaFiles.OrderBy(m => m.Id)
                    .Select(m => new
                    {
                        m.Id,
                        m.MediaType,
                        m.MimeType,
                        m.SizeBytes,
                        m.DurationS,
                    })
                    .ToList(),
                Threat = db
                    .Classifications.Where(c => c.ReportId == r.Id)
                    .OrderByDescending(c => c.Source == ClassificationSource.Officer)
                    .ThenByDescending(c => c.CreatedAt)
                    .Select(c => new { c.ThreatLevel, c.Source })
                    .FirstOrDefault(),
            })
            .ToListAsync(cancellationToken);

        return
        [
            .. rows.Select(r => new PanelReportDto(
                r.Id,
                r.ReportedAt,
                r.ReceivedAt,
                r.Status.ToString(),
                r.Latitude,
                r.Longitude,
                r.GpsAccuracyM,
                r.Description,
                r.ReporterName,
                r.Media.Count,
                ReportStatusTransitions.AllowedFrom(r.Status).Select(s => s.ToString()).ToList(),
                [
                    .. r.Media.Select(m => new MediaInfoDto(
                        m.Id,
                        m.MediaType.ToString(),
                        m.MimeType,
                        m.SizeBytes,
                        m.DurationS
                    )),
                ],
                r.Threat == null ? null : (int)r.Threat.ThreatLevel,
                r.Threat?.Source.ToString()
            )),
        ];
    }
}
