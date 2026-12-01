using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using Zaliczenie.ApiService.Data;
using Zaliczenie.ApiService.Data.Entities;
using Zaliczenie.ApiService.Dto;
using Zaliczenie.ApiService.Enums;
using Zaliczenie.ApiService.Hubs;
using Zaliczenie.ApiService.Hubs.Interfaces;
using Zaliczenie.ApiService.Iot;
using Zaliczenie.ApiService.Repositories;
using Zaliczenie.ApiService.Services;
using Zaliczenie.ApiService.Storage.Interfaces;
using Zaliczenie.ApiService.Tests.TestInfrastructure;
using Zaliczenie.ApiService.Threats.Interfaces;
using Zaliczenie.Contracts;

namespace Zaliczenie.ApiService.Tests.Services;

/// <summary>
/// Real database and tracking; SignalR, media storage and the classification queue
/// are substitutes.
/// </summary>
[Collection(DatabaseCollection.Name)]
[Trait("Category", "Database")]
public class IotIngestionServiceTests(PostgresFixture postgres) : IAsyncLifetime
{
    private static readonly byte[] Key = IotEnvelopeCrypto.MasterKeyFromSecret(
        "iot-ingestion-tests-master-secret-0123456789"
    );

    private readonly IHubContext<ReportsHub, IReportsHubClient> hub = Substitute.For<
        IHubContext<ReportsHub, IReportsHubClient>
    >();

    private readonly IMediaStorage storage = Substitute.For<IMediaStorage>();

    private TestDatabase database = null!;
    private AppDbContext db = null!;

    public async Task InitializeAsync()
    {
        database = await postgres.CreateDatabaseAsync();
        db = database.NewContext();
        storage
            .SaveAsync(default!, default!, default)
            .ReturnsForAnyArgs(new StoredMediaDto("local://segment", 123, new string('b', 64)));
    }

    public async Task DisposeAsync() => await db.DisposeAsync();

    private IotIngestionService Service() =>
        new(
            db,
            storage,
            hub,
            NullLogger<IotIngestionService>.Instance,
            new TrackingService(
                Substitute.For<IClassificationQueue>(),
                hub,
                new TrackedObjectRepository(db),
                new TrackPointRepository(db),
                NullLogger<TrackingService>.Instance
            )
        );

    private async Task<IotDevice> DeviceAsync(
        IotDeviceType type = IotDeviceType.Radar,
        DeviceStatus status = DeviceStatus.Online
    )
    {
        var device = (await db.StationWithDevicesAsync(status)).Devices[0];
        device.DeviceType = type;
        await db.SaveChangesAsync();
        return device;
    }

    private static EncryptedEnvelope Envelope(string sender, DeviceTelemetry telemetry) =>
        IotEnvelopeCrypto.Seal(telemetry, sender, IotMessageTypes.Telemetry, Key, DateTime.UtcNow);

    private static DeviceTelemetry Telemetry(
        string? payload = null,
        params SensorDetectionDto[] detections
    ) =>
        new(
            "Radar",
            DateTime.UtcNow.AddSeconds(-1),
            DateTime.UtcNow,
            payload,
            payload is null ? null : "application/octet-stream",
            detections
        );

    private static SensorDetectionDto Detection(double? lat = 52.23, string? label = "drone") =>
        new(DateTime.UtcNow, lat, 21.01, 80, 500, 45, 12, 0.9, label);

    private static DeviceHealth Health(string status, string? details = null) =>
        new(DateTime.UtcNow, status, true, 21, 10, status == "Ok" ? null : "E42", details);

    // ---------- Telemetry ----------

    [Fact]
    public async Task SaveTelemetry_UnknownDevice_ReturnsFalse()
    {
        var telemetry = Telemetry(null, Detection());

        Assert.False(
            await Service().SaveTelemetryAsync(Envelope("unknown", telemetry), telemetry, default)
        );
        Assert.False(await db.SensorDetections.AnyAsync());
    }

    [Fact]
    public async Task SaveTelemetry_RadarDetections_AreSavedAndStartATrack()
    {
        var radar = await DeviceAsync();
        var telemetry = Telemetry(null, Detection(label: "drone_radar"));

        var ok = await Service()
            .SaveTelemetryAsync(Envelope(radar.SerialNumber, telemetry), telemetry, default);

        Assert.True(ok);
        await using var check = database.NewContext();
        var detection = await check.SensorDetections.SingleAsync();
        Assert.Equal(radar.Id, detection.DeviceId);
        Assert.Null(detection.SegmentId);
        Assert.Contains("drone_radar", detection.Raw);
        Assert.Equal(1, await check.TrackedObjects.CountAsync());
        Assert.NotNull((await check.IotDevices.SingleAsync()).LastSeenAt);
        await storage.DidNotReceiveWithAnyArgs().SaveAsync(default!, default!, default);
    }

    [Fact]
    public async Task SaveTelemetry_NonRadar_SavesDetectionsWithoutTracking()
    {
        var camera = await DeviceAsync(IotDeviceType.CameraVisible);
        var telemetry = Telemetry(null, Detection());

        await Service()
            .SaveTelemetryAsync(Envelope(camera.SerialNumber, telemetry), telemetry, default);

        Assert.Equal(1, await db.SensorDetections.CountAsync());
        Assert.False(await db.TrackedObjects.AnyAsync());
    }

    [Fact]
    public async Task SaveTelemetry_WithPayload_StoresEncryptedSegment()
    {
        var radar = await DeviceAsync();
        var telemetry = Telemetry(Convert.ToBase64String([1, 2, 3]), Detection(), Detection());

        await Service()
            .SaveTelemetryAsync(Envelope(radar.SerialNumber, telemetry), telemetry, default);

        await storage
            .Received(1)
            .SaveAsync(Arg.Any<Stream>(), ".iotenc", Arg.Any<CancellationToken>());
        await using var check = database.NewContext();
        var segment = await check.SensorDataSegments.SingleAsync();
        Assert.Equal("local://segment", segment.StorageUri);
        Assert.Equal("AES-256-GCM", segment.EncryptionAlgo);
        using var metadata = System.Text.Json.JsonDocument.Parse(segment.Metadata!);
        Assert.Equal(2, metadata.RootElement.GetProperty("detections").GetInt32());
        Assert.All(
            await check.SensorDetections.ToListAsync(),
            d => Assert.Equal(segment.Id, d.SegmentId)
        );
    }

    [Fact]
    public async Task SaveTelemetry_FromOfflineDevice_BringsItBackOnlineAndNotifies()
    {
        var radar = await DeviceAsync(status: DeviceStatus.Offline);
        var telemetry = Telemetry();

        await Service()
            .SaveTelemetryAsync(Envelope(radar.SerialNumber, telemetry), telemetry, default);

        await using var check = database.NewContext();
        Assert.Equal(DeviceStatus.Online, (await check.IotDevices.SingleAsync()).Status);
        await hub
            .Clients.All.Received(1)
            .DeviceStatusChanged(Arg.Is<IotDeviceDto>(d => d.Status == "Online"));
    }

    // ---------- Health ----------

    [Fact]
    public async Task SaveHealth_UnknownDevice_ReturnsFalse()
    {
        Assert.False(await Service().SaveHealthAsync("unknown", Health("Ok"), default));
    }

    [Theory]
    [InlineData("Ok", DeviceStatus.Online, false)]
    [InlineData("Degraded", DeviceStatus.Degraded, true)]
    [InlineData("Fault", DeviceStatus.Fault, true)]
    [InlineData("NoPower", DeviceStatus.NoPower, true)]
    [InlineData("NoResponse", DeviceStatus.Offline, true)]
    [InlineData("nonsense", DeviceStatus.Fault, true)]
    public async Task SaveHealth_MapsStatus_AndNotifiesOnlyOnChange(
        string status,
        DeviceStatus expected,
        bool changed
    )
    {
        var device = await DeviceAsync();

        Assert.True(
            await Service().SaveHealthAsync(device.SerialNumber, Health(status, "opis"), default)
        );

        await using var check = database.NewContext();
        Assert.Equal(expected, (await check.IotDevices.SingleAsync()).Status);
        var report = await check.DeviceHealthReports.SingleAsync();
        Assert.Contains("opis", report.Details);
        await hub
            .Clients.All.Received(changed ? 1 : 0)
            .DeviceStatusChanged(Arg.Any<IotDeviceDto>());
    }

    // ---------- Silent devices ----------

    [Fact]
    public async Task MarkSilentDevices_MarksOldAndNeverSeen_SkipsMaintenanceAndRecent()
    {
        var old = await DeviceAsync();
        old.LastSeenAt = DateTime.UtcNow.AddMinutes(-10);
        var neverSeen = await DeviceAsync();
        var recent = await DeviceAsync();
        recent.LastSeenAt = DateTime.UtcNow;
        var maintenance = await DeviceAsync(status: DeviceStatus.Maintenance);
        await db.SaveChangesAsync();

        await Service().MarkSilentDevicesAsync(TimeSpan.FromMinutes(1), default);

        await using var check = database.NewContext();
        var statuses = await check.IotDevices.ToDictionaryAsync(d => d.Id, d => d.Status);
        Assert.Equal(DeviceStatus.Offline, statuses[old.Id]);
        Assert.Equal(DeviceStatus.Offline, statuses[neverSeen.Id]);
        Assert.Equal(DeviceStatus.Online, statuses[recent.Id]);
        Assert.Equal(DeviceStatus.Maintenance, statuses[maintenance.Id]);

        var reports = await check.DeviceHealthReports.ToListAsync();
        Assert.Equal(2, reports.Count);
        Assert.All(reports, r => Assert.Equal("NO_RESPONSE", r.ErrorCode));
        await hub.Clients.All.ReceivedWithAnyArgs(2).DeviceStatusChanged(default!);
    }

    [Fact]
    public async Task MarkSilentDevices_NothingSilent_DoesNothing()
    {
        var device = await DeviceAsync();
        device.LastSeenAt = DateTime.UtcNow;
        await db.SaveChangesAsync();

        await Service().MarkSilentDevicesAsync(TimeSpan.FromMinutes(1), default);

        Assert.False(await db.DeviceHealthReports.AnyAsync());
        await hub.Clients.All.DidNotReceiveWithAnyArgs().DeviceStatusChanged(default!);
    }
}
