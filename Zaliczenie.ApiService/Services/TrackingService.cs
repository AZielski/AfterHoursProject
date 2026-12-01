using Microsoft.AspNetCore.SignalR;
using Zaliczenie.ApiService.Data.Entities;
using Zaliczenie.ApiService.Enums;
using Zaliczenie.ApiService.Hubs;
using Zaliczenie.ApiService.Hubs.Interfaces;
using Zaliczenie.ApiService.Repositories.Interfaces;
using Zaliczenie.ApiService.Services.Interfaces;
using Zaliczenie.ApiService.Threats.Interfaces;
using Zaliczenie.Contracts;

namespace Zaliczenie.ApiService.Services;

public class TrackingService(
    IClassificationQueue classificationQueue,
    IHubContext<ReportsHub, IReportsHubClient> hub,
    ITrackedObjectsRepository trackedObjectsRepository,
    ITrackPointRepository trackPointRepository,
    ILogger<TrackingService> logger
) : ITrackingService
{
    private static readonly TimeSpan AssociationWindow = TimeSpan.FromSeconds(10);
    private const double GateM = 300;
    private const int FirstAssessmentPoints = 5;
    private const int ReassessEveryPoints = 15;

    public async Task AssociateAsync(
        IReadOnlyList<SensorDetection> radarDetections,
        CancellationToken cancellationToken
    )
    {
        foreach (var detection in radarDetections)
        {
            if (detection.Latitude is not { } lat || detection.Longitude is not { } lon)
            {
                continue;
            }

            var since = detection.DetectedAt - AssociationWindow;
            var candidates = (
                await trackedObjectsRepository.GetActiveSeenSince(since, cancellationToken)
            )
                .Select(t => new
                {
                    t.Id,
                    Last = t
                        .TrackPoints.OrderByDescending(p => p.ObservedAt)
                        .Select(p => new { p.Latitude, p.Longitude })
                        .FirstOrDefault(),
                })
                .ToList();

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

                await trackedObjectsRepository.Add(track, cancellationToken);
            }
            else
            {
                track = await trackedObjectsRepository.GetById(best.Id, cancellationToken);

                if (best.Distance > 1)
                {
                    heading = (float)
                        GeoMath.BearingDeg(best.Last!.Latitude, best.Last.Longitude, lat, lon);
                }
            }

            track.LastSeenAt = detection.DetectedAt;

            var trackPoint = new TrackPoint
            {
                TrackedObject = track,
                ObservedAt = detection.DetectedAt,
                Latitude = lat,
                Longitude = lon,
                AltitudeM = detection.AltitudeM,
                SpeedMps = detection.SpeedMps,
                HeadingDeg = heading,
                DetectionId = detection.Id,
            };

            await trackPointRepository.Add(trackPoint, cancellationToken);

            if (best is null && logger.IsEnabled(LogLevel.Information))
            {
                logger.LogInformation(
                    "Śledzenie: nowy obiekt {TrackId} ({Lat:F5}, {Lon:F5})",
                    track.Id,
                    lat,
                    lon
                );
            }

            var pointCount = await trackPointRepository.CountTrackPointsForId(
                track.Id,
                cancellationToken
            );

            if (
                pointCount == FirstAssessmentPoints
                || (pointCount > FirstAssessmentPoints && pointCount % ReassessEveryPoints == 0)
            )
            {
                await classificationQueue.EnqueueTrackAsync(track.Id, cancellationToken);
            }

            await NotifyTrackAsync(track.Id, cancellationToken);
        }
    }

    public async Task MarkLostTracksAsync(TimeSpan silence, CancellationToken cancellationToken)
    {
        var threshold = DateTime.UtcNow - silence;
        var lost = (
            await trackedObjectsRepository.GetActiveWithinTreshold(threshold, cancellationToken)
        ).ToList();

        if (lost.Count == 0)
        {
            return;
        }

        foreach (var track in lost)
        {
            track.Status = TrackedObjectStatus.Lost;
        }

        // The tracks are already tracked by the context; persist the status change.
        await trackedObjectsRepository.SaveChangesAsync(cancellationToken);

        foreach (var id in lost.Select(t => t.Id))
        {
            if (logger.IsEnabled(LogLevel.Information))
            {
                logger.LogInformation("Tracking: object lost {TrackId}", id);
            }
            await NotifyTrackAsync(id, cancellationToken);
        }
    }

    public async Task NotifyTrackAsync(long trackId, CancellationToken cancellationToken)
    {
        try
        {
            var tracked = await trackedObjectsRepository.GetById(trackId, cancellationToken);

            if (tracked is not null)
            {
                await hub.Clients.All.TrackUpdated(tracked.ToTrackDto());
            }
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Could not report path {Id}", trackId);
        }
    }
}
