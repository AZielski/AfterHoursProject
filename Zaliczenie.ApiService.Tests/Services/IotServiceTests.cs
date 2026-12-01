using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using Zaliczenie.ApiService.Data;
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
/// Real repositories, ingestion, key provider and replay guard on a test database;
/// only SignalR, media storage and the classification queue are substitutes.
/// </summary>
[Collection(DatabaseCollection.Name)]
[Trait("Category", "Database")]
public class IotServiceTests(PostgresFixture postgres) : IAsyncLifetime
{
    private const string Secret = "iot-service-tests-master-secret-0123456789";
    private const string Station = "bs-42";
    private const string Radar = "bs-42-radar";

    private static readonly byte[] MasterKey = IotEnvelopeCrypto.MasterKeyFromSecret(Secret);

    private readonly ReplayGuard replayGuard = new(new MemoryCache(new MemoryCacheOptions()));
    private TestDatabase database = null!;
    private AppDbContext db = null!;

    public async Task InitializeAsync()
    {
        database = await postgres.CreateDatabaseAsync();
        db = database.NewContext();
    }

    public async Task DisposeAsync() => await db.DisposeAsync();

    private IotService Service()
    {
        var hub = Substitute.For<IHubContext<ReportsHub, IReportsHubClient>>();
        var tracking = new TrackingService(
                Substitute.For<IClassificationQueue>(),
                hub,
                new TrackedObjectRepository(db),
                new TrackPointRepository(db),
                NullLogger<TrackingService>.Instance
            );
        var keys = new IotKeyProvider(
            new ConfigurationBuilder()
                .AddInMemoryCollection(
                    new Dictionary<string, string?> { ["Iot:MasterKey"] = Secret }
                )
                .Build()
        );

        return new IotService(
            NullLogger<IotService>.Instance,
            new DeviceHealthReportsRepository(db),
            keys,
            replayGuard,
            new IotIngestionService(
                db,
                Substitute.For<IMediaStorage>(),
                hub,
                NullLogger<IotIngestionService>.Instance,
                tracking
            ),
            new BaseStationRepository(db),
            new TrackedObjectRepository(db),
            new ClassificationRepository(db),
            new IotDevicesRepository(db)
        );
    }

    private static EncryptedEnvelope Seal<T>(
        T payload,
        string sender,
        string type,
        DateTime? sentAt = null,
        byte[]? key = null
    ) => IotEnvelopeCrypto.Seal(payload, sender, type, key ?? MasterKey, sentAt ?? DateTime.UtcNow);

    private static StationRegistration Registration(string stationCode = Station) =>
        new(
            stationCode,
            "Stacja testowa",
            52.2297,
            21.0122,
            100,
            [new DeviceRegistration(Radar, "Radar", "Acme", "R-1", "drv", "1.0", "2.0")]
        );

    private static DeviceHealth Health(string status = "Ok") =>
        new(DateTime.UtcNow, status, true, 23.5, 15, null, null);

    private async Task RegisterAsync(IotService service) =>
        Assert.Equal(
            IotServiceResultStatus.Ok,
            await service.TryReceive(
                Seal(Registration(), Station, IotMessageTypes.Register),
                default
            )
        );

    // ---------- TryReceive ----------

    [Fact]
    public async Task TryReceive_Registration_CreatesStationWithDevices()
    {
        var status = await Service()
            .TryReceive(Seal(Registration(), Station, IotMessageTypes.Register), default);

        Assert.Equal(IotServiceResultStatus.Ok, status);
        await using var check = database.NewContext();
        var station = await check.BaseStations.Include(s => s.Devices).SingleAsync();
        Assert.Equal(Station, station.Code);
        var device = Assert.Single(station.Devices);
        Assert.Equal(Radar, device.SerialNumber);
        Assert.Equal(IotDeviceType.Radar, device.DeviceType);
    }

    [Fact]
    public async Task TryReceive_RegistrationForAnotherStationCode_IsRejected()
    {
        var status = await Service()
            .TryReceive(Seal(Registration("bs-other"), Station, IotMessageTypes.Register), default);

        Assert.Equal(IotServiceResultStatus.BadRequest, status);
        await using var check = database.NewContext();
        Assert.False(await check.BaseStations.AnyAsync());
    }

    [Fact]
    public async Task TryReceive_HealthFromRegisteredDevice_IsSaved()
    {
        var service = Service();
        await RegisterAsync(service);

        var status = await service.TryReceive(
            Seal(Health("Degraded"), Radar, IotMessageTypes.Health),
            default
        );

        Assert.Equal(IotServiceResultStatus.Ok, status);
        await using var check = database.NewContext();
        var report = await check.DeviceHealthReports.SingleAsync();
        Assert.Equal(HealthStatus.Degraded, report.Status);
    }

    [Fact]
    public async Task TryReceive_HealthFromUnknownDevice_IsRejected()
    {
        var status = await Service()
            .TryReceive(Seal(Health(), "bs-99-ghost", IotMessageTypes.Health), default);

        Assert.Equal(IotServiceResultStatus.BadRequest, status);
    }

    [Fact]
    public async Task TryReceive_SameEnvelopeTwice_SecondIsReplay()
    {
        var service = Service();
        await RegisterAsync(service);
        var envelope = Seal(Health(), Radar, IotMessageTypes.Health);

        Assert.Equal(IotServiceResultStatus.Ok, await service.TryReceive(envelope, default));
        Assert.Equal(IotServiceResultStatus.Conflict, await service.TryReceive(envelope, default));

        await using var check = database.NewContext();
        Assert.Equal(1, await check.DeviceHealthReports.CountAsync());
    }

    [Theory]
    [InlineData(-5)]
    [InlineData(5)]
    public async Task TryReceive_TimestampOutsideTwoMinutes_IsRejected(int minutesOff)
    {
        var envelope = Seal(
            Health(),
            Radar,
            IotMessageTypes.Health,
            DateTime.UtcNow.AddMinutes(minutesOff)
        );

        Assert.Equal(IotServiceResultStatus.BadTime, await Service().TryReceive(envelope, default));
    }

    [Fact]
    public async Task TryReceive_TamperedCiphertext_CannotBeDecrypted()
    {
        var envelope = Seal(Health(), Radar, IotMessageTypes.Health);
        var bytes = Convert.FromBase64String(envelope.Ciphertext);
        bytes[0] ^= 0x01;

        var status = await Service()
            .TryReceive(envelope with { Ciphertext = Convert.ToBase64String(bytes) }, default);

        Assert.Equal(IotServiceResultStatus.CannotDecipher, status);
    }

    [Fact]
    public async Task TryReceive_SealedWithAnotherKey_CannotBeDecrypted()
    {
        var foreignKey = IotEnvelopeCrypto.MasterKeyFromSecret(
            "someone-elses-secret-0123456789abcdef"
        );
        var envelope = Seal(Health(), Radar, IotMessageTypes.Health, key: foreignKey);

        Assert.Equal(
            IotServiceResultStatus.CannotDecipher,
            await Service().TryReceive(envelope, default)
        );
    }

    [Fact]
    public async Task TryReceive_InvalidBase64_IsRejected()
    {
        var envelope = Seal(Health(), Radar, IotMessageTypes.Health) with
        {
            Nonce = "%%% nie base64 %%%",
        };

        Assert.Equal(
            IotServiceResultStatus.NotCorrectFormat,
            await Service().TryReceive(envelope, default)
        );
    }

    [Fact]
    public async Task TryReceive_UnknownMessageType_IsRejected()
    {
        var status = await Service().TryReceive(Seal(Health(), Radar, "firmware-update"), default);

        Assert.Equal(IotServiceResultStatus.UknownMessageType, status);
    }

    // ---------- Panel queries ----------

    [Fact]
    public async Task GetDevices_IncludesStationAndLatestHealthData()
    {
        var station = await db.StationAsync("bs-01", "Śródmieście", DeviceStatus.Online);
        await db.HealthReportAsync(
            station.Devices[0],
            DateTime.UtcNow.AddHours(-1),
            errorCode: "OLD",
            temperatureC: 10
        );
        await db.HealthReportAsync(
            station.Devices[0],
            DateTime.UtcNow,
            errorCode: "E-FAN",
            temperatureC: 55
        );
        db.ChangeTracker.Clear(); // like a new request: nothing preloaded

        var device = Assert.Single(await Service().GetDevices(default));

        Assert.Equal("bs-01", device.StationCode);
        Assert.Equal("Śródmieście", device.StationName);
        Assert.Equal("Online", device.Status);
        Assert.Equal("E-FAN", device.LastErrorCode);
        Assert.Equal(55, device.TemperatureC);
    }

    [Fact]
    public async Task GetHealth_MapsStatusAndReadsMessageFromJsonDetails()
    {
        var device = (await db.StationWithDevicesAsync(DeviceStatus.Fault)).Devices[0];
        await db.HealthReportAsync(
            device,
            DateTime.UtcNow.AddMinutes(-1),
            HealthStatus.Fault,
            details: """{"message":"Brak zasilania"}"""
        );
        // details is a jsonb column; without a "message" field the raw JSON is returned
        await db.HealthReportAsync(
            device,
            DateTime.UtcNow.AddMinutes(-2),
            details: """{"code":"X-1"}"""
        );

        var health = await Service().GetHealth(device.Id, take: null, default);

        Assert.Equal(2, health.Count);
        Assert.Equal("Fault", health[0].Status);
        Assert.Equal("Brak zasilania", health[0].Details);
        Assert.Contains("X-1", health[1].Details);
    }

    [Fact]
    public async Task GetHealth_UnknownDevice_ReturnsEmptyList()
    {
        Assert.Empty(await Service().GetHealth(9999, 20, default));
    }

    [Fact]
    public async Task GetStations_ReturnsStationsFromRepository()
    {
        await db.StationAsync("bs-01", "Śródmieście", DeviceStatus.Online, DeviceStatus.Offline);

        var station = Assert.Single(await Service().GetStations(default));

        Assert.Equal("bs-01", station.Code);
        Assert.Equal(2, station.DevicesTotal);
        Assert.Equal(1, station.DevicesOk);
    }

    [Theory]
    [InlineData(30, 2)]
    [InlineData(0, 1)] // clamped to 1 minute → only the track seen just now
    [InlineData(-10, 1)]
    public async Task GetTracks_UsesMinutesWindow_ClampedToAtLeastOneMinute(
        int minutes,
        int expected
    )
    {
        var now = DateTime.UtcNow;
        var fresh = await db.TrackAsync();
        var tenMinutesAgo = await db.TrackAsync();
        tenMinutesAgo.LastSeenAt = now.AddMinutes(-10);
        await db.SaveChangesAsync();
        await db.TrackPointAsync(fresh, now, 52.1, 21.1);
        await db.TrackPointAsync(tenMinutesAgo, now.AddMinutes(-10), 52.2, 21.2);

        var tracks = await Service().GetTracks(minutes, default);

        Assert.Equal(expected, tracks.Count);
    }

    [Fact]
    public async Task GetTracksClassifications_ReturnsThatTracksClassifications()
    {
        var track = await db.TrackAsync();
        var ai = await db.AiClassificationAsync(track: track, level: 4);
        await db.AiClassificationAsync(track: await db.TrackAsync());

        var result = await Service().GetTracksClassifications(track.Id, default);

        Assert.Equal(ai.Id, Assert.Single(result).Id);
    }
}
