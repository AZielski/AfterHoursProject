using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using Zaliczenie.ApiService.Data;
using Zaliczenie.ApiService.Data.Entities;
using Zaliczenie.ApiService.Enums;
using Zaliczenie.ApiService.Hubs;
using Zaliczenie.ApiService.Hubs.Interfaces;
using Zaliczenie.ApiService.Repositories;
using Zaliczenie.ApiService.Services;
using Zaliczenie.ApiService.Tests.TestInfrastructure;
using Zaliczenie.ApiService.Threats.Interfaces;
using Zaliczenie.Contracts;

namespace Zaliczenie.ApiService.Tests.Services;

/// <summary>Real database; SignalR and the classification queue are substitutes.</summary>
[Collection(DatabaseCollection.Name)]
[Trait("Category", "Database")]
public class TrackingServiceTests(PostgresFixture postgres) : IAsyncLifetime
{
    private const double Lat = 52.2300;
    private const double Lon = 21.0100;

    private readonly IHubContext<ReportsHub, IReportsHubClient> hub = Substitute.For<
        IHubContext<ReportsHub, IReportsHubClient>
    >();

    private readonly IClassificationQueue queue = Substitute.For<IClassificationQueue>();

    private TestDatabase database = null!;
    private AppDbContext db = null!;
    private IotDevice radar = null!;

    public async Task InitializeAsync()
    {
        database = await postgres.CreateDatabaseAsync();
        db = database.NewContext();
        radar = (await db.StationWithDevicesAsync(DeviceStatus.Online)).Devices[0];
    }

    public async Task DisposeAsync() => await db.DisposeAsync();

    private TrackingService Service() =>
        new(
            queue,
            hub,
            new TrackedObjectRepository(db),
            new TrackPointRepository(db),
            NullLogger<TrackingService>.Instance
        );

    private async Task<SensorDetection> DetectionAsync(
        DateTime at,
        double? latitude = Lat,
        double? longitude = Lon
    )
    {
        var detection = new SensorDetection
        {
            DeviceId = radar.Id,
            DetectedAt = at,
            Latitude = latitude,
            Longitude = longitude,
            AltitudeM = 90,
            SpeedMps = 15,
        };
        db.SensorDetections.Add(detection);
        await db.SaveChangesAsync();
        return detection;
    }

    [Fact]
    public async Task Associate_FirstDetection_CreatesActiveTrackWithPointAndNotifies()
    {
        var at = DateTime.UtcNow;
        var detection = await DetectionAsync(at);

        await Service().AssociateAsync([detection], default);

        await using var check = database.NewContext();
        var track = await check.TrackedObjects.Include(t => t.TrackPoints).SingleAsync();
        Assert.Equal(TrackedObjectStatus.Active, track.Status);
        Assert.Equal("unknown", track.ObjectType);
        var point = Assert.Single(track.TrackPoints);
        Assert.Equal(detection.Id, point.DetectionId);
        Assert.Equal(Lat, point.Latitude);
        Assert.Null(point.HeadingDeg);
        await hub.Clients.All.Received(1).TrackUpdated(Arg.Is<TrackDto>(t => t.Id == track.Id));
    }

    [Fact]
    public async Task Associate_DetectionWithoutPosition_IsSkipped()
    {
        var detection = await DetectionAsync(DateTime.UtcNow, latitude: null);

        await Service().AssociateAsync([detection], default);

        Assert.False(await db.TrackedObjects.AnyAsync());
    }

    [Fact]
    public async Task Associate_NearbyDetection_JoinsExistingTrackWithHeading()
    {
        var at = DateTime.UtcNow;
        var service = Service();
        await service.AssociateAsync([await DetectionAsync(at)], default);

        // ~111 m north: inside the 300 m gate.
        await service.AssociateAsync(
            [await DetectionAsync(at.AddSeconds(2), Lat + 0.001)],
            default
        );

        await using var check = database.NewContext();
        var track = await check.TrackedObjects.Include(t => t.TrackPoints).SingleAsync();
        Assert.Equal(2, track.TrackPoints.Count);
        var second = track.TrackPoints.OrderBy(p => p.ObservedAt).Last();
        Assert.NotNull(second.HeadingDeg);
        Assert.InRange(second.HeadingDeg!.Value, 0, 1); // heading north
        Assert.Equal(at.AddSeconds(2), track.LastSeenAt, TimeSpan.FromMilliseconds(1));
    }

    [Fact]
    public async Task Associate_FarAwayOrTooLateDetection_StartsNewTrack()
    {
        var at = DateTime.UtcNow;
        var service = Service();
        await service.AssociateAsync([await DetectionAsync(at)], default);

        // ~1.1 km away.
        await service.AssociateAsync([await DetectionAsync(at.AddSeconds(1), Lat + 0.01)], default);
        // Same place, but after the 10 s association window.
        await service.AssociateAsync([await DetectionAsync(at.AddSeconds(30))], default);

        Assert.Equal(3, await db.TrackedObjects.CountAsync());
    }

    [Fact]
    public async Task Associate_FifthPoint_QueuesTrackForAssessment()
    {
        var at = DateTime.UtcNow;
        var service = Service();

        for (var i = 0; i < 4; i++)
        {
            await service.AssociateAsync([await DetectionAsync(at.AddSeconds(i))], default);
        }

        await queue.DidNotReceiveWithAnyArgs().EnqueueTrackAsync(default, default);

        await service.AssociateAsync([await DetectionAsync(at.AddSeconds(4))], default);

        var trackId = (await db.TrackedObjects.SingleAsync()).Id;
        await queue.Received(1).EnqueueTrackAsync(trackId, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task MarkLostTracks_MarksOnlyActiveTracksSilentLongerThanLimit()
    {
        var silent = await db.TrackAsync();
        silent.LastSeenAt = DateTime.UtcNow.AddMinutes(-5);
        var recent = await db.TrackAsync();
        await db.SaveChangesAsync();

        await Service().MarkLostTracksAsync(TimeSpan.FromSeconds(20), default);

        await using var check = database.NewContext();
        Assert.Equal(
            TrackedObjectStatus.Lost,
            (await check.TrackedObjects.SingleAsync(t => t.Id == silent.Id)).Status
        );
        Assert.Equal(
            TrackedObjectStatus.Active,
            (await check.TrackedObjects.SingleAsync(t => t.Id == recent.Id)).Status
        );
    }

    [Fact]
    public async Task MarkLostTracks_NothingSilent_DoesNotNotify()
    {
        await db.TrackAsync();

        await Service().MarkLostTracksAsync(TimeSpan.FromSeconds(20), default);

        await hub.Clients.All.DidNotReceiveWithAnyArgs().TrackUpdated(default!);
    }

    [Fact]
    public async Task NotifyTrack_UnknownTrack_SendsNothing()
    {
        await Service().NotifyTrackAsync(12345, CancellationToken.None);

        await hub.Clients.All.DidNotReceiveWithAnyArgs().TrackUpdated(default!);
    }
}
