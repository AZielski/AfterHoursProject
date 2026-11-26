using Zaliczenie.ApiService.Repositories.Interfaces;
using Zaliczenie.ApiService.Services.Interfaces;
using Zaliczenie.Contracts;

namespace Zaliczenie.ApiService.Services;

public class DashboardService(
    IAlertRepository alertRepository,
    IReportRepository reportRepository,
    IDevicesRepository devicesRepository,
    IClassificationRepository classificationRepository,
    ITrackedObjectsRepository trackedObjectsRepository
) : IDashboardService
{
    public async Task<DashboardStatsDto> GetStats(int hours, CancellationToken ct)
    {
        hours = Math.Clamp(hours, 1, 24 * 30);

        var now = DateTime.UtcNow;
        var from = now.AddHours(-hours);

        var openAlerts = await alertRepository.GetOngoingCount(ct);
        var unackAlerts = await alertRepository.GetUnpickedCount(ct);
        var pending = await reportRepository.GetPendingCount(ct);
        var activeTracks = await trackedObjectsRepository.GetActiveCount(ct);
        var devTotal = await devicesRepository.GetTotalDevices(ct);
        var devOnline = await devicesRepository.GetOnlineDevices(ct);

        var perHour = await reportRepository.GetPerHourReports(from, ct);

        var start = new DateTime(
            from.Year,
            from.Month,
            from.Day,
            from.Hour,
            0,
            0,
            DateTimeKind.Utc
        );

        var buckets = Enumerable
            .Range(0, hours + 1)
            .Select(i => start.AddHours(i))
            .Select(h => new TimeBucketDto(
                h,
                perHour.FirstOrDefault(p => p.DateTime == h.Date && p.Hour == h.Hour)?.Count ?? 0
            ))
            .ToList();

        var byStatus = await reportRepository.GetByStatus(ct);
        var levels = await classificationRepository.GetLevels(from, ct);
        var levelCounts = new int[5];

        foreach (var l in levels)
        {
            levelCounts[l.Level] = l.Count;
        }

        var (aiTotal, aiAgreed) = await classificationRepository.GetAiAgreement(from, ct);
        var decisionMinutes = await reportRepository.GetDecisionTimeInMinutes(from, ct);
        double? median = Median(decisionMinutes);

        return new DashboardStatsDto(
            openAlerts,
            unackAlerts,
            pending,
            activeTracks,
            devOnline,
            devTotal,
            median,
            buckets,
            byStatus.Select(s => new CountByKeyDto(s.ReportStatus.ToString(), s.Count)).ToList(),
            levelCounts,
            aiAgreed,
            aiTotal
        );
    }

    private static double? Median(List<double> values)
    {
        if (values.Count == 0)
        {
            return null;
        }

        var sorted = values.Order().ToList();
        var mid = sorted.Count / 2;

        return sorted.Count % 2 == 1 ? sorted[mid] : (sorted[mid - 1] + sorted[mid]) / 2;
    }
}
