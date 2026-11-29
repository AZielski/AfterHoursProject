using NSubstitute;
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

    public DashboardServiceTests()
    {
        reports.GetPerHourReports(default, default).ReturnsForAnyArgs([]);
        reports.GetByStatus(default).ReturnsForAnyArgs([]);
        reports.GetDecisionTimeInMinutes(default, default).ReturnsForAnyArgs([]);
        classifications.GetLevels(default, default).ReturnsForAnyArgs([]);
        classifications.GetAiAgreement(default, default).ReturnsForAnyArgs((0, 0));
    }

    private DashboardService Service() => new(alerts, reports, devices, classifications, tracks);

    [Fact]
    public async Task GetStats_PassesThroughCounters()
    {
        alerts.GetOngoingCount(default).ReturnsForAnyArgs(5);
        alerts.GetUnpickedCount(default).ReturnsForAnyArgs(2);
        reports.GetPendingCount(default).ReturnsForAnyArgs(7);
        tracks.GetActiveCount(default).ReturnsForAnyArgs(3);
        devices.GetTotalDevices(default).ReturnsForAnyArgs(8);
        devices.GetOnlineDevices(default).ReturnsForAnyArgs(6);
        classifications.GetAiAgreement(default, default).ReturnsForAnyArgs((10, 7));

        var stats = await Service().GetStats(24, default);

        Assert.Equal(5, stats.OpenAlerts);
        Assert.Equal(2, stats.UnacknowledgedAlerts);
        Assert.Equal(7, stats.PendingReports);
        Assert.Equal(3, stats.ActiveTracks);
        Assert.Equal(8, stats.DevicesTotal);
        Assert.Equal(6, stats.DevicesOnline);
        Assert.Equal(10, stats.AiTotal);
        Assert.Equal(7, stats.AiAgreed);
    }

    [Theory]
    [InlineData(24, 25)]
    [InlineData(0, 2)] // clamped to 1 hour
    [InlineData(-5, 2)]
    [InlineData(10_000, 24 * 30 + 1)] // clamped to 30 days
    public async Task GetStats_ClampsHours_AndReturnsOneBucketPerHour(
        int hours,
        int expectedBuckets
    )
    {
        var stats = await Service().GetStats(hours, default);

        Assert.Equal(expectedBuckets, stats.ReportsOverTime.Count);
    }

    [Fact]
    public async Task GetStats_QueriesRepositoriesFromStartOfPeriod()
    {
        var before = DateTime.UtcNow.AddHours(-6);

        await Service().GetStats(6, default);

        await reports
            .Received(1)
            .GetPerHourReports(
                Arg.Is<DateTime>(from => from >= before && from <= DateTime.UtcNow.AddHours(-6)),
                Arg.Any<CancellationToken>()
            );
    }

    [Fact]
    public async Task GetStats_FillsHourBucketsFromRepository_MissingHoursAreZero()
    {
        var now = DateTime.UtcNow;
        var hourAgo = now.AddHours(-1);
        reports
            .GetPerHourReports(default, default)
            .ReturnsForAnyArgs([new PerHourReportsDto(hourAgo.Date, hourAgo.Hour, 4)]);

        var stats = await Service().GetStats(3, default);

        var bucket = stats.ReportsOverTime.Single(b =>
            b.StartUtc.Date == hourAgo.Date && b.StartUtc.Hour == hourAgo.Hour
        );
        Assert.Equal(4, bucket.Count);
        Assert.Equal(4, stats.ReportsOverTime.Sum(b => b.Count));
        Assert.All(stats.ReportsOverTime, b => Assert.Equal(0, b.StartUtc.Minute));
    }

    [Fact]
    public async Task GetStats_MapsThreatLevelsToFixedArrayOfFive()
    {
        classifications
            .GetLevels(default, default)
            .ReturnsForAnyArgs([
                new ClassificationLevelsDto(0, 2),
                new ClassificationLevelsDto(4, 9),
            ]);

        var stats = await Service().GetStats(24, default);

        Assert.Equal([2, 0, 0, 0, 9], stats.ThreatLevelCounts);
    }

    [Fact]
    public async Task GetStats_MapsStatusCountsByName()
    {
        reports
            .GetByStatus(default)
            .ReturnsForAnyArgs([new ByStatusReportsDto(ReportStatus.UnderReview, 3)]);

        var stats = await Service().GetStats(24, default);

        var entry = Assert.Single(stats.ReportsByStatus);
        Assert.Equal("UnderReview", entry.Key);
        Assert.Equal(3, entry.Count);
    }

    [Theory]
    [InlineData(new double[] { }, null)]
    [InlineData(new double[] { 7 }, 7.0)]
    [InlineData(new double[] { 30, 10, 20 }, 20.0)] // odd count, unsorted input
    [InlineData(new double[] { 40, 10, 20, 30 }, 25.0)] // even count → mean of the middle two
    public async Task GetStats_MedianDecisionTime(double[] minutes, double? expected)
    {
        reports.GetDecisionTimeInMinutes(default, default).ReturnsForAnyArgs([.. minutes]);

        var stats = await Service().GetStats(24, default);

        Assert.Equal(expected, stats.MedianDecisionMinutes);
    }
}
