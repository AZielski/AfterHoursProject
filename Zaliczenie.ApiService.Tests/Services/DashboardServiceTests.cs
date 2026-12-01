using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using NSubstitute;
using NSubstitute.ExceptionExtensions;
using Zaliczenie.ApiService.Dto;
using Zaliczenie.ApiService.Enums;
using Zaliczenie.ApiService.Repositories.Interfaces;
using Zaliczenie.ApiService.Services;

namespace Zaliczenie.ApiService.Tests.Services;

public class DashboardServiceTests
{
    private readonly IAlertRepository alerts = Substitute.For<IAlertRepository>();
    private readonly IReportRepository reports = Substitute.For<IReportRepository>();
    private readonly IDevicesRepository devices = Substitute.For<IDevicesRepository>();
    private readonly IClassificationRepository classifications =
        Substitute.For<IClassificationRepository>();
    private readonly ITrackedObjectsRepository tracks = Substitute.For<ITrackedObjectsRepository>();

    // In-memory stand-in for Redis; same IDistributedCache contract.
    private readonly MemoryDistributedCache cache = new MemoryDistributedCache(
        Options.Create(new MemoryDistributedCacheOptions())
    );

    public DashboardServiceTests()
    {
        reports.GetPerHourReports(default, default).ReturnsForAnyArgs([]);
        reports.GetByStatus(default).ReturnsForAnyArgs([]);
        reports.GetDecisionTimeInMinutes(default, default).ReturnsForAnyArgs([]);
        classifications.GetLevels(default, default).ReturnsForAnyArgs([]);
        classifications.GetAiAgreement(default, default).ReturnsForAnyArgs((0, 0));
    }

    private DashboardService Service(IDistributedCache? withCache = null) =>
        new(
            alerts,
            reports,
            devices,
            classifications,
            tracks,
            withCache ?? cache,
            NullLogger<DashboardService>.Instance
        );

    // ---------- Live counters ----------

    [Fact]
    public async Task GetLive_PassesThroughCounters()
    {
        alerts.GetOngoingCount(default).ReturnsForAnyArgs(5);
        alerts.GetUnpickedCount(default).ReturnsForAnyArgs(2);
        reports.GetPendingCount(default).ReturnsForAnyArgs(7);
        tracks.GetActiveCount(default).ReturnsForAnyArgs(3);
        devices.GetTotalDevices(default).ReturnsForAnyArgs(8);
        devices.GetOnlineDevices(default).ReturnsForAnyArgs(6);

        var live = await Service().GetLive(default);

        Assert.Equal(5, live.OpenAlerts);
        Assert.Equal(2, live.UnacknowledgedAlerts);
        Assert.Equal(7, live.PendingReports);
        Assert.Equal(3, live.ActiveTracks);
        Assert.Equal(8, live.DevicesTotal);
        Assert.Equal(6, live.DevicesOnline);
    }

    [Fact]
    public async Task GetLive_IsNeverCached()
    {
        alerts.GetOngoingCount(default).ReturnsForAnyArgs(1, 4);
        var service = Service();

        Assert.Equal(1, (await service.GetLive(default)).OpenAlerts);
        Assert.Equal(4, (await service.GetLive(default)).OpenAlerts);
    }

    // ---------- Trends: computation ----------

    [Fact]
    public async Task GetTrends_PassesThroughAiAgreement_AndStampsGenerationTime()
    {
        classifications.GetAiAgreement(default, default).ReturnsForAnyArgs((10, 7));
        var before = DateTime.UtcNow;

        var trends = await Service().GetTrends(24, default);

        Assert.Equal(10, trends.AiTotal);
        Assert.Equal(7, trends.AiAgreed);
        Assert.Equal(24, trends.Hours);
        Assert.InRange(trends.GeneratedAtUtc, before, DateTime.UtcNow);
    }

    [Theory]
    [InlineData(24, 24, 25)]
    [InlineData(0, 1, 2)] // clamped to 1 hour
    [InlineData(-5, 1, 2)]
    [InlineData(10_000, 24 * 30, 24 * 30 + 1)] // clamped to 30 days
    public async Task GetTrends_ClampsHours_AndReturnsOneBucketPerHour(
        int hours,
        int expectedHours,
        int expectedBuckets
    )
    {
        var trends = await Service().GetTrends(hours, default);

        Assert.Equal(expectedHours, trends.Hours);
        Assert.Equal(expectedBuckets, trends.ReportsOverTime.Count);
    }

    [Fact]
    public async Task GetTrends_QueriesRepositoriesFromStartOfPeriod()
    {
        var before = DateTime.UtcNow.AddHours(-6);

        await Service().GetTrends(6, default);

        await reports
            .Received(1)
            .GetPerHourReports(
                Arg.Is<DateTime>(from => from >= before && from <= DateTime.UtcNow.AddHours(-6)),
                Arg.Any<CancellationToken>()
            );
    }

    [Fact]
    public async Task GetTrends_FillsHourBucketsFromRepository_MissingHoursAreZero()
    {
        var now = DateTime.UtcNow;
        var hourAgo = now.AddHours(-1);
        reports
            .GetPerHourReports(default, default)
            .ReturnsForAnyArgs([new PerHourReportsDto(hourAgo.Date, hourAgo.Hour, 4)]);

        var trends = await Service().GetTrends(3, default);

        var bucket = trends.ReportsOverTime.Single(b =>
            b.StartUtc.Date == hourAgo.Date && b.StartUtc.Hour == hourAgo.Hour
        );
        Assert.Equal(4, bucket.Count);
        Assert.Equal(4, trends.ReportsOverTime.Sum(b => b.Count));
        Assert.All(trends.ReportsOverTime, b => Assert.Equal(0, b.StartUtc.Minute));
    }

    [Fact]
    public async Task GetTrends_MapsThreatLevelsToFixedArrayOfFive()
    {
        classifications
            .GetLevels(default, default)
            .ReturnsForAnyArgs([
                new ClassificationLevelsDto(0, 2),
                new ClassificationLevelsDto(4, 9),
            ]);

        var trends = await Service().GetTrends(24, default);

        Assert.Equal([2, 0, 0, 0, 9], trends.ThreatLevelCounts);
    }

    [Fact]
    public async Task GetTrends_MapsStatusCountsByName()
    {
        reports
            .GetByStatus(default)
            .ReturnsForAnyArgs([new ByStatusReportsDto(ReportStatus.UnderReview, 3)]);

        var trends = await Service().GetTrends(24, default);

        var entry = Assert.Single(trends.ReportsByStatus);
        Assert.Equal("UnderReview", entry.Key);
        Assert.Equal(3, entry.Count);
    }

    [Theory]
    [InlineData(new double[] { }, null)]
    [InlineData(new double[] { 7 }, 7.0)]
    [InlineData(new double[] { 30, 10, 20 }, 20.0)] // odd count, unsorted input
    [InlineData(new double[] { 40, 10, 20, 30 }, 25.0)] // even count → mean of the middle two
    public async Task GetTrends_MedianDecisionTime(double[] minutes, double? expected)
    {
        reports.GetDecisionTimeInMinutes(default, default).ReturnsForAnyArgs([.. minutes]);

        var trends = await Service().GetTrends(24, default);

        Assert.Equal(expected, trends.MedianDecisionMinutes);
    }

    // ---------- Trends: caching ----------

    [Fact]
    public async Task GetTrends_SecondCallWithinTtl_IsServedFromCache()
    {
        classifications.GetAiAgreement(default, default).ReturnsForAnyArgs((10, 7), (99, 99));

        var first = await Service().GetTrends(24, default);
        // A new service instance (as per request in the API) still sees the shared cache.
        var second = await Service().GetTrends(24, default);

        Assert.Equal(10, second.AiTotal);
        Assert.Equal(first.GeneratedAtUtc, second.GeneratedAtUtc);
        await reports
            .Received(1)
            .GetPerHourReports(Arg.Any<DateTime>(), Arg.Any<CancellationToken>());
        Assert.NotNull(await cache.GetAsync(DashboardService.TrendsCacheKey(24)));
    }

    [Fact]
    public async Task GetTrends_DifferentRanges_AreCachedSeparately()
    {
        var day = await Service().GetTrends(24, default);
        var week = await Service().GetTrends(168, default);

        Assert.Equal(24, day.Hours);
        Assert.Equal(168, week.Hours);
        await reports
            .Received(2)
            .GetPerHourReports(Arg.Any<DateTime>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task GetTrends_ClampedHoursShareOneCacheEntry()
    {
        await Service().GetTrends(10_000, default);
        await Service().GetTrends(720, default);

        await reports
            .Received(1)
            .GetPerHourReports(Arg.Any<DateTime>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task GetTrends_CacheUnavailable_FallsBackToDatabase()
    {
        var broken = Substitute.For<IDistributedCache>();
        broken
            .GetAsync(default!, default)
            .ThrowsAsyncForAnyArgs(new InvalidOperationException("Redis down"));
        broken
            .SetAsync(default!, default!, default!, default)
            .ThrowsAsyncForAnyArgs(new InvalidOperationException("Redis down"));
        classifications.GetAiAgreement(default, default).ReturnsForAnyArgs((10, 7));

        var trends = await Service(broken).GetTrends(24, default);

        Assert.Equal(10, trends.AiTotal);
    }
}
