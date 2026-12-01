using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;
using Zaliczenie.ApiService.Data;
using Zaliczenie.ApiService.Data.Entities;
using Zaliczenie.ApiService.Enums;
using Zaliczenie.ApiService.Hubs;
using Zaliczenie.ApiService.Hubs.Interfaces;
using Zaliczenie.ApiService.Services.Interfaces;
using Zaliczenie.ApiService.Threats.Interfaces;
using Zaliczenie.Contracts;

namespace Zaliczenie.ApiService.Services;

public class TrackingService(
    AppDbContext db,
    IClassificationQueue classificationQueue,
    IHubContext<ReportsHub, IReportsHubClient> hub,
    ILogger<TrackingService> logger
) : ITrackingService
{
    private static readonly TimeSpan AssociationWindow = TimeSpan.FromSeconds(10);
    private const double GateM = 300;
    private const int FirstAssessmentPoints = 5;
    private const int ReassessEveryPoints = 15;

    public async Task AssociateAsync(
        IReadOnlyList<SensorDetection> radarDetections,
        CancellationToken ct
    )
    {
        foreach (var detection in radarDetections)
        {
            if (detection.Latitude is not { } lat || detection.Longitude is not { } lon)
            {
                continue;
            }

            var since = detection.DetectedAt - AssociationWindow;
            var candidates = await db
                .TrackedObjects.Where(t =>
                    t.Status == TrackedObjectStatus.Active && t.LastSeenAt >= since
                )
                .Select(t => new
                {
                    t.Id,
                    Last = t
                        .TrackPoints.OrderByDescending(p => p.ObservedAt)
                        .Select(p => new { p.Latitude, p.Longitude })
                        .FirstOrDefault(),
                })
                .ToListAsync(ct);

            var best = candidates
                .Where(c => c.Last is not null)
                .Select(c => new
                {
                    c.Id,
                    c.Last,
                    Distance = GeoMath.DistanceM(c.Last!.Latitude, c.Last.Longitude, lat, lon),
                })
                .Where(c => c.Distance <= GateM)
                .OrderBy(c => c.Distance)
                .FirstOrDefault();

            TrackedObject track;
            float? heading = null;

            if (best is null)
            {
                track = new TrackedObject
                {
                    FirstSeenAt = detection.DetectedAt,
                    LastSeenAt = detection.DetectedAt,
                    Status = TrackedObjectStatus.Active,
                    ObjectType = "unknown",
                };

                db.TrackedObjects.Add(track);
            }
            else
            {
                track = await db.TrackedObjects.SingleAsync(t => t.Id == best.Id, ct);

                if (best.Distance > 1)
                {
                    heading = (float)
                        GeoMath.BearingDeg(best.Last!.Latitude, best.Last.Longitude, lat, lon);
                }
            }

            track.LastSeenAt = detection.DetectedAt;
            db.TrackPoints.Add(
                new TrackPoint
                {
                    TrackedObject = track,
                    ObservedAt = detection.DetectedAt,
                    Latitude = lat,
                    Longitude = lon,
                    AltitudeM = detection.AltitudeM,
                    SpeedMps = detection.SpeedMps,
                    HeadingDeg = heading,
                    DetectionId = detection.Id,
                }
            );

            await db.SaveChangesAsync(ct);

            if (best is null)
            {
                logger.LogInformation(
                    "Śledzenie: nowy obiekt {TrackId} ({Lat:F5}, {Lon:F5})",
                    track.Id,
                    lat,
                    lon
                );
            }

            var pointCount = await db.TrackPoints.CountAsync(
                p => p.TrackedObjectId == track.Id,
                ct
            );
            if (
                pointCount == FirstAssessmentPoints
                || (pointCount > FirstAssessmentPoints && pointCount % ReassessEveryPoints == 0)
            )
            {
                await classificationQueue.EnqueueTrackAsync(track.Id, ct);
            }

            await NotifyTrackAsync(track.Id);
        }
    }

    public async Task MarkLostTracksAsync(TimeSpan silence, CancellationToken ct)
    {
        var threshold = DateTime.UtcNow - silence;
        var lost = await db
            .TrackedObjects.Where(t =>
                t.Status == TrackedObjectStatus.Active && t.LastSeenAt < threshold
            )
            .ToListAsync(ct);

        if (lost.Count == 0)
        {
            return;
        }

        foreach (var track in lost)
        {
            track.Status = TrackedObjectStatus.Lost;
        }

        await db.SaveChangesAsync(ct);

        foreach (var track in lost)
        {
            logger.LogInformation("Śledzenie: utracono obiekt {TrackId}", track.Id);
            await NotifyTrackAsync(track.Id);
        }
    }

    public async Task NotifyTrackAsync(long trackId)
    {
        try
        {
            var dto = (
                await TrackQueries.LoadAsync(
                    db.TrackedObjects.Where(t => t.Id == trackId),
                    CancellationToken.None
                )
            ).SingleOrDefault();

            if (dto is not null)
            {
                await hub.Clients.All.TrackUpdated(dto);
            }
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Nie udało się powiadomić o trasie {Id}", trackId);
        }
    }
}
