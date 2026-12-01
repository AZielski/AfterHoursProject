using Zaliczenie.ApiService;
using Zaliczenie.ApiService.Enums;
using Zaliczenie.ApiService.Repositories;
using Zaliczenie.ApiService.Tests.TestInfrastructure;

namespace Zaliczenie.ApiService.Tests.Repositories;

/// <summary>Repositories added with the IoT controller: stations, devices, health reports and tracks.</summary>
[Collection(DatabaseCollection.Name)]
[Trait("Category", "Database")]
public class IotRepositoriesTests(PostgresFixture postgres)
{
    // ---------- BaseStationRepository ----------

    [Fact]
    public async Task GetBaseStations_SortedByCode_WithDeviceCounts()
    {
        var database = await postgres.CreateDatabaseAsync();
        await using var db = database.NewContext();
        await db.StationAsync(
            "bs-02",
            "Mokotów",
            DeviceStatus.Online,
            DeviceStatus.Fault,
            DeviceStatus.Online
        );
        await db.StationAsync("bs-01", "Śródmieście", DeviceStatus.Offline);
        await db.StationAsync("bs-03", "Bez urządzeń");

        var stations = await new BaseStationRepository(db).GetBaseStations(default);

        Assert.Equal(["bs-01", "bs-02", "bs-03"], stations.Select(s => s.Code));
        var mokotow = stations[1];
        Assert.Equal("Mokotów", mokotow.Name);
        Assert.Equal(3, mokotow.DevicesTotal);
        Assert.Equal(2, mokotow.DevicesOk);
        Assert.Equal(0, stations[0].DevicesOk);
        Assert.Equal(0, stations[2].DevicesTotal);
    }

    // ---------- DeviceHealthReportsRepository ----------

    [Fact]
    public async Task GetHealthData_OnlyThatDevice_NewestFirst_RespectsTake()
    {
        var database = await postgres.CreateDatabaseAsync();
        await using var db = database.NewContext();
        var station = await db.StationWithDevicesAsync(DeviceStatus.Online, DeviceStatus.Online);
        var device = station.Devices[0];
        var other = station.Devices[1];
        var now = DateTime.UtcNow;
        await db.HealthReportAsync(device, now.AddMinutes(-30), HealthStatus.Ok);
        await db.HealthReportAsync(device, now.AddMinutes(-10), HealthStatus.Degraded, "E-TEMP");
        await db.HealthReportAsync(device, now.AddMinutes(-20), HealthStatus.Ok);
        await db.HealthReportAsync(other, now, HealthStatus.Fault);

        var rows = (
            await new DeviceHealthReportsRepository(db).GetHealthData(device.Id, take: 2, default)
        ).ToList();

        Assert.Equal(2, rows.Count);
        Assert.Equal(HealthStatus.Degraded, rows[0].Status);
        Assert.Equal("E-TEMP", rows[0].ErrorCode);
        Assert.True(rows[0].TestedAt > rows[1].TestedAt);
    }

    [Theory]
    [InlineData(0, 1)] // at least one
    [InlineData(-5, 1)]
    [InlineData(1000, 3)] // at most 200, here limited by the data
    public async Task GetHealthData_TakeIsClamped(int take, int expected)
    {
        var database = await postgres.CreateDatabaseAsync();
        await using var db = database.NewContext();
        var device = (await db.StationWithDevicesAsync(DeviceStatus.Online)).Devices[0];

        for (var i = 0; i < 3; i++)
        {
            await db.HealthReportAsync(device, DateTime.UtcNow.AddMinutes(-i));
        }

        var rows = await new DeviceHealthReportsRepository(db).GetHealthData(
            device.Id,
            take,
            default
        );

        Assert.Equal(expected, rows.Count());
    }

    // ---------- IotDevicesRepository ----------

    [Fact]
    public async Task GetIotDevices_LoadsStationAndOnlyLatestHealthReport_SortedByStationThenSerial()
    {
        var database = await postgres.CreateDatabaseAsync();
        await using (var seed = database.NewContext())
        {
            var b = await seed.StationAsync("bs-b", "B", DeviceStatus.Online);
            await seed.StationAsync("bs-a", "A", DeviceStatus.Online, DeviceStatus.Fault);
            var device = b.Devices[0];
            await seed.HealthReportAsync(device, DateTime.UtcNow.AddHours(-1), errorCode: "OLD");
            await seed.HealthReportAsync(
                device,
                DateTime.UtcNow,
                errorCode: "NEW",
                temperatureC: 41
            );
        }

        // fresh context: nothing is in the change tracker, so only explicitly loaded data is there
        await using var db = database.NewContext();
        var devices = await new IotDevicesRepository(db).GetIotDevices(default);

        Assert.Equal(["bs-a", "bs-a", "bs-b"], devices.Select(d => d.BaseStation.Code));
        Assert.True(string.CompareOrdinal(devices[0].SerialNumber, devices[1].SerialNumber) < 0);
        var withHealth = devices[2];
        var latest = Assert.Single(withHealth.HealthReports);
        Assert.Equal("NEW", latest.ErrorCode);
    }

    // ---------- TrackedObjectRepository.GetRecentlySeen ----------

    [Fact]
    public async Task GetRecentlySeen_ReturnsTracksSinceDate_NewestFirst_WithLastPointAndPath()
    {
        var database = await postgres.CreateDatabaseAsync();
        await using var db = database.NewContext();
        var now = DateTime.UtcNow;

        var recent = await db.TrackAsync();
        recent.LastSeenAt = now.AddMinutes(-1);
        var older = await db.TrackAsync(TrackedObjectStatus.Lost);
        older.LastSeenAt = now.AddMinutes(-10);
        var tooOld = await db.TrackAsync();
        tooOld.LastSeenAt = now.AddHours(-3);
        await db.SaveChangesAsync();

        await db.TrackPointAsync(recent, now.AddMinutes(-3), 52.10, 21.00);
        await db.TrackPointAsync(recent, now.AddMinutes(-1), 52.20, 21.10); // last point
        await db.TrackPointAsync(older, now.AddMinutes(-10), 52.30, 21.30);
        await db.TrackPointAsync(tooOld, now.AddHours(-3), 52.40, 21.40);

        var tracks = (
            await new TrackedObjectRepository(db).GetRecentlySeen(now.AddMinutes(-30), default)
        ).ToTrackDto();

        Assert.Equal([recent.Id, older.Id], tracks.Select(t => t.Id));
        var first = tracks[0];
        Assert.Equal(52.20, first.Latitude);
        Assert.Equal(21.10, first.Longitude);
        Assert.Equal(2, first.PointCount);
        Assert.Equal(
            [
                [52.10, 21.00],
                [52.20, 21.10],
            ],
            first.Path
        );
        Assert.Equal("Lost", tracks[1].Status);
    }

    [Fact]
    public async Task GetRecentlySeen_SkipsTracksWithoutPoints_AndListsDetectingStationsOnce()
    {
        var database = await postgres.CreateDatabaseAsync();
        await using var db = database.NewContext();
        var station = await db.StationAsync(
            "bs-07",
            "Wola",
            DeviceStatus.Online,
            DeviceStatus.Online
        );
        var withPoints = await db.TrackAsync();
        await db.TrackAsync(); // no points yet
        await db.TrackPointAsync(withPoints, DateTime.UtcNow, 52.1, 21.1, station.Devices[0]);
        await db.TrackPointAsync(withPoints, DateTime.UtcNow, 52.2, 21.2, station.Devices[1]);
        await db.TrackPointAsync(withPoints, DateTime.UtcNow, 52.3, 21.3); // e.g. from a report

        var tracks = (
            await new TrackedObjectRepository(db).GetRecentlySeen(
                DateTime.UtcNow.AddHours(-1),
                default
            )
        ).ToTrackDto();

        var track = Assert.Single(tracks);
        Assert.Equal(withPoints.Id, track.Id);
        Assert.Equal(["bs-07"], track.StationCodes);
    }

    // ---------- ClassificationRepository.TrackClassifications ----------

    [Fact]
    public async Task TrackClassifications_OnlyThatTrack_NewestFirst_WithOfficerName()
    {
        var database = await postgres.CreateDatabaseAsync();
        await using var db = database.NewContext();
        var track = await db.TrackAsync();
        var otherTrack = await db.TrackAsync();
        var officer = await db.UserAsync(displayName: "Piotr Oficer", role: UserRole.Officer);
        var ai = await db.AiClassificationAsync(
            track: track,
            level: 3,
            createdAt: DateTime.UtcNow.AddMinutes(-5)
        );
        var review = await db.OfficerReviewAsync(ai, officer, level: 1, createdAt: DateTime.UtcNow);
        await db.AiClassificationAsync(track: otherTrack);

        var result = await new ClassificationRepository(db).TrackClassifications(track.Id, default);

        Assert.Equal([review.Id, ai.Id], result.Select(c => c.Id));
        Assert.Equal("Officer", result[0].Source);
        Assert.Equal("Piotr Oficer", result[0].OfficerName);
        Assert.Equal(ai.Id, result[0].BasedOnAiId);
        Assert.Equal("Ai", result[1].Source);
        Assert.Equal("heuristic", result[1].AiModel);
    }
}
