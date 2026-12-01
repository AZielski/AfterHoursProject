using System.Text.Json;
using Microsoft.Extensions.Caching.Distributed;
using Zaliczenie.ApiService.Repositories.Interfaces;
using Zaliczenie.ApiService.Services.Interfaces;
using Zaliczenie.Contracts;

namespace Zaliczenie.ApiService.Services;

public class DashboardService(
    IAlertRepository alertRepository,
    IReportRepository reportRepository,
    IDevicesRepository devicesRepository,
    IClassificationRepository classificationRepository,
    ITrackedObjectsRepository trackedObjectsRepository,
    IDistributedCache cache,
    ILogger<DashboardService> logger
) : IDashboardService
{
    /// <summary>How long computed trends are reused before they are recalculated.</summary>
    public static readonly TimeSpan TrendsCacheDuration = TimeSpan.FromMinutes(20);

    private static readonly JsonSerializerOptions Json = JsonSerializerOptions.Web;

    public async Task<DashboardLiveDto> GetLive(CancellationToken ct)
    {
        return new DashboardLiveDto(
            await alertRepository.GetOngoingCount(ct),
            await alertRepository.GetUnpickedCount(ct),
            await reportRepository.GetPendingCount(ct),
            await trackedObjectsRepository.GetActiveCount(ct),
            await devicesRepository.GetOnlineDevices(ct),
            await devicesRepository.GetTotalDevices(ct)
        );
    }

    public async Task<DashboardTrendsDto> GetTrends(int hours, CancellationToken ct)
    {
        hours = Math.Clamp(hours, 1, 24 * 30);
        var key = TrendsCacheKey(hours);

        var cached = await TryReadAsync(key, ct);

        if (cached is not null)
        {
            return cached;
        }

        var trends = await ComputeTrends(hours, ct);
        await TryWriteAsync(key, trends, ct);
        return trends;
    }

    public static string TrendsCacheKey(int hours) => $"dashboard:trends:{hours}";

    // The cache is an optimisation: if Redis is down the dashboard still works from the database.
    private async Task<DashboardTrendsDto?> TryReadAsync(string key, CancellationToken ct)
    {
        try
        {
            var bytes = await cache.GetAsync(key, ct);
            return bytes is null
                ? null
                : JsonSerializer.Deserialize<DashboardTrendsDto>(bytes, Json);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogWarning(
                ex,
                "Dashboard cache read failed for {Key}; computing from database",
                key
            );
            return null;
        }
    }

    private async Task TryWriteAsync(string key, DashboardTrendsDto trends, CancellationToken ct)
    {
        try
        {
            await cache.SetAsync(
                key,
                JsonSerializer.SerializeToUtf8Bytes(trends, Json),
                new DistributedCacheEntryOptions
                {
                    AbsoluteExpirationRelativeToNow = TrendsCacheDuration,
                },
                ct
            );
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogWarning(ex, "Dashboard cache write failed for {Key}", key);
        }
    }

    private async Task<DashboardTrendsDto> ComputeTrends(int hours, CancellationToken ct)
    {
        var now = DateTime.UtcNow;
        var from = now.AddHours(-hours);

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

        return new DashboardTrendsDto(
            hours,
            now,
            Median(decisionMinutes),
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
