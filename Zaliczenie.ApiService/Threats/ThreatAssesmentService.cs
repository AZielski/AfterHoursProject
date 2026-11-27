using System.Text.Json;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;
using Zaliczenie.ApiService.Data;
using Zaliczenie.ApiService.Data.Entities;
using Zaliczenie.ApiService.Enums;
using Zaliczenie.ApiService.Hubs;
using Zaliczenie.ApiService.Hubs.Interfaces;
using Zaliczenie.ApiService.Iot;
using Zaliczenie.ApiService.Services.Interfaces;
using Zaliczenie.ApiService.Threats.Data;
using Zaliczenie.ApiService.Threats.Interfaces;
using Zaliczenie.Contracts;

namespace Zaliczenie.ApiService.Threats;

public class ThreatAssessmentService(
    AppDbContext db,
    IThreatClassifier classifier,
    IHubContext<ReportsHub, IReportsHubClient> hub,
    ILogger<ThreatAssessmentService> logger,
    IReportService reportService,
    TrackingService tracking
)
{
    public async Task RunAiAssessmentAsync(long reportId, CancellationToken cancellationToken)
    {
        if (
            await db.Classifications.AnyAsync(
                c => c.ReportId == reportId && c.Source == ClassificationSource.Ai,
                cancellationToken
            )
        )
        {
            return;
        }

        var report = await db
            .Reports.Where(r => r.Id == reportId)
            .Select(r => new
            {
                r.Id,
                r.ReporterId,
                r.Description,
                r.ReportedAt,
                r.Latitude,
                r.Longitude,
                r.DeviceInfo,
                HasVideo = r.MediaFiles.Any(m => m.MediaType == MediaKind.Video),
            })
            .SingleOrDefaultAsync(cancellationToken);

        if (report is null)
        {
            return;
        }

        const double latDelta = 0.009; // ≈ 1 km
        var lonDelta = 0.009 / Math.Cos(report.Latitude * Math.PI / 180);
        var witnesses = await db.Reports.CountAsync(
            r =>
                r.ReporterId != report.ReporterId
                && r.ReportedAt >= report.ReportedAt.AddMinutes(-30)
                && r.ReportedAt <= report.ReportedAt.AddMinutes(30)
                && r.Latitude >= report.Latitude - latDelta
                && r.Latitude <= report.Latitude + latDelta
                && r.Longitude >= report.Longitude - lonDelta
                && r.Longitude <= report.Longitude + lonDelta,
            cancellationToken
        );

        var confirmedBySensors = await db.TrackPoints.AnyAsync(
            p =>
                p.ObservedAt >= report.ReportedAt.AddMinutes(-5)
                && p.ObservedAt <= report.ReportedAt.AddMinutes(5)
                && p.Latitude >= report.Latitude - latDelta
                && p.Latitude <= report.Latitude + latDelta
                && p.Longitude >= report.Longitude - lonDelta
                && p.Longitude <= report.Longitude + lonDelta,
            cancellationToken
        );

        var suggestion = await classifier.ClassifyAsync(
            new ThreatInput(
                report.Description,
                report.ReportedAt,
                report.HasVideo,
                ReadMockFlag(report.DeviceInfo),
                witnesses,
                confirmedBySensors
            ),
            cancellationToken
        );

        var classification = new Classification
        {
            ReportId = reportId,
            ThreatLevel = (short)suggestion.Level,
            ObjectType = suggestion.ObjectType,
            Source = ClassificationSource.Ai,
            AiModelName = suggestion.ModelName,
            AiModelVersion = suggestion.ModelVersion,
            Confidence = (float)suggestion.Confidence,
            Justification = string.Join(" ", suggestion.Reasons),
        };
        db.Classifications.Add(classification);
        await db.SaveChangesAsync(cancellationToken);

        logger.LogInformation(
            "Klasyfikacja AI: zgłoszenie {Id} → poziom {Level} (pewność {Confidence:P0})",
            reportId,
            suggestion.Level,
            suggestion.Confidence
        );

        await UpdateAlertsAsync(classification, actorId: null, cancellationToken);
        await NotifyReportUpdatedAsync(reportId);
    }

    public async Task<ClassificationDto?> ClassifyByOfficerAsync(
        long reportId,
        ClassifyReportRequest request,
        User officer,
        CancellationToken cancellationToken
    )
    {
        if (!await db.Reports.AnyAsync(r => r.Id == reportId, cancellationToken))
        {
            return null;
        }

        var classification = new Classification
        {
            ReportId = reportId,
            ThreatLevel = (short)request.ThreatLevel,
            ObjectType = request.ObjectType,
            Source = ClassificationSource.Officer,
            OfficerId = officer.Id,
            BasedOnAiId = request.BasedOnAiId,
            Justification = request.Justification.Trim(),
        };
        db.Classifications.Add(classification);

        db.AuditLog.Add(
            new AuditLog
            {
                UserId = officer.Id,
                Action = "classify_report",
                EntityType = "report",
                EntityId = reportId.ToString(),
                Details = JsonSerializer.Serialize(
                    new
                    {
                        level = request.ThreatLevel,
                        request.BasedOnAiId,
                        request.Justification,
                    }
                ),
            }
        );

        await db.SaveChangesAsync(cancellationToken);

        await UpdateAlertsAsync(classification, officer.Id, cancellationToken);
        await NotifyReportUpdatedAsync(reportId);

        return await ClassificationsQuery(reportId)
            .FirstAsync(c => c.Id == classification.Id, cancellationToken);
    }

    /// <summary>
    /// Applies a saved officer review: the same alert rules as before (>= 3 raises, &lt; 3 closes),
    /// updates the track's threat level and notifies the panel.
    /// </summary>
    public async Task ApplyOfficerDecisionAsync(
        Classification review,
        CancellationToken cancellationToken
    )
    {
        if (review.TrackedObjectId is long trackId)
        {
            var track = await db.TrackedObjects.SingleAsync(
                t => t.Id == trackId,
                cancellationToken
            );
            track.CurrentThreatLevel = review.ThreatLevel;
            await db.SaveChangesAsync(cancellationToken);
        }

        await UpdateAlertsAsync(review, review.OfficerId, cancellationToken);

        if (review.ReportId is long reportId)
        {
            await NotifyReportUpdatedAsync(reportId);
        }
        else if (review.TrackedObjectId is long tracked)
        {
            await tracking.NotifyTrackAsync(tracked);
        }
    }

    public IQueryable<ClassificationDto> ClassificationsQuery(long reportId) =>
        db
            .Classifications.Where(c => c.ReportId == reportId)
            .OrderByDescending(c => c.CreatedAt)
            .Select(c => new ClassificationDto(
                c.Id,
                c.ThreatLevel,
                c.ObjectType,
                c.Source.ToString(),
                c.Confidence,
                c.AiModelName,
                c.Officer != null ? c.Officer.DisplayName : null,
                c.BasedOnAiId,
                c.Justification,
                c.CreatedAt
            ));

    private async Task UpdateAlertsAsync(
        Classification classification,
        Guid? actorId,
        CancellationToken cancellationToken
    )
    {
        var open = db.Alerts.Where(a =>
            a.Status == AlertStatus.New || a.Status == AlertStatus.Acknowledged
        );

        open = classification.ReportId is { } reportId
            ? open.Where(a => a.Classification.ReportId == reportId)
            : open.Where(a =>
                (a.TrackedObjectId ?? a.Classification.TrackedObjectId)
                == classification.TrackedObjectId
            );
        var openAlert = await open.FirstOrDefaultAsync(cancellationToken);

        if (classification.ThreatLevel >= ThreatScale.AlertThreshold)
        {
            if (openAlert is null)
            {
                var alert = new Alert
                {
                    ClassificationId = classification.Id,
                    TrackedObjectId = classification.TrackedObjectId,
                    ThreatLevel = classification.ThreatLevel,
                    Status = AlertStatus.New,
                };
                db.Alerts.Add(alert);
                await db.SaveChangesAsync(cancellationToken);

                logger.LogWarning(
                    "ALERT {AlertId}: zgłoszenie {ReportId}, poziom {Level}",
                    alert.Id,
                    classification.ReportId,
                    classification.ThreatLevel
                );
                await NotifyAlertAsync(alert.Id, raised: true);
            }
            else if (classification.ThreatLevel > openAlert.ThreatLevel)
            {
                openAlert.ThreatLevel = classification.ThreatLevel;
                openAlert.ClassificationId = classification.Id;
                await db.SaveChangesAsync(cancellationToken);
                await NotifyAlertAsync(openAlert.Id, raised: true);
            }
        }
        else if (openAlert is not null && classification.Source == ClassificationSource.Officer)
        {
            openAlert.Status =
                classification.ThreatLevel == 0 ? AlertStatus.FalseAlarm : AlertStatus.Resolved;
            openAlert.ResolvedAt = DateTime.UtcNow;
            openAlert.AcknowledgedById ??= actorId;
            await db.SaveChangesAsync(cancellationToken);
            await NotifyAlertAsync(openAlert.Id, raised: false);
        }
    }

    public IQueryable<AlertDto> AlertsQuery(IQueryable<Alert> alerts)
    {
        return alerts.Select(a => new AlertDto(
            a.Id,
            a.Classification.ReportId,
            a.ThreatLevel,
            a.Status.ToString(),
            a.CreatedAt,
            a.Classification.Source.ToString(),
            a.AcknowledgedBy != null ? a.AcknowledgedBy.DisplayName : null,
            a.Classification.Report != null
                ? (double?)a.Classification.Report.Latitude
                : a.Classification.TrackedObject!.TrackPoints.OrderByDescending(p =>
                        p.ObservedAt
                    )
                    .Select(p => (double?)p.Latitude)
                    .FirstOrDefault(),
            a.Classification.Report != null
                ? (double?)a.Classification.Report.Longitude
                : a.Classification.TrackedObject!.TrackPoints.OrderByDescending(p =>
                        p.ObservedAt
                    )
                    .Select(p => (double?)p.Longitude)
                    .FirstOrDefault(),
            a.TrackedObjectId ?? a.Classification.TrackedObjectId
        ));
    }

    public async Task NotifyAlertAsync(long alertId, bool raised)
    {
        try
        {
            var dto = await AlertsQuery(db.Alerts.Where(a => a.Id == alertId)).SingleAsync();

            if (raised)
            {
                await hub.Clients.All.AlertRaised(dto);
            }
            else
            {
                await hub.Clients.All.AlertUpdated(dto);
            }
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Nie udało się powiadomić o alercie {Id}", alertId);
        }
    }

    private async Task NotifyReportUpdatedAsync(long reportId)
    {
        try
        {
            var dto = await reportService.GetPanelReport(500, CancellationToken.None);
            await hub.Clients.All.ReportUpdated(dto.First(x => x.Id == reportId));
        }
        catch (Exception ex)
        {
            logger.LogWarning(
                ex,
                "Nie udało się powiadomić o aktualizacji zgłoszenia {Id}",
                reportId
            );
        }
    }

    private static bool ReadMockFlag(string? deviceInfo)
    {
        if (string.IsNullOrEmpty(deviceInfo))
        {
            return false;
        }

        try
        {
            using var doc = JsonDocument.Parse(deviceInfo);
            return doc.RootElement.TryGetProperty("LocationFromMockProvider", out var v)
                && v.ValueKind == JsonValueKind.True;
        }
        catch (JsonException)
        {
            return false;
        }
    }

    public async Task RunTrackAssessmentAsync(long trackId, CancellationToken cancellationToken)
    {
        var points = await db
            .TrackPoints.Where(p => p.TrackedObjectId == trackId && p.Detection != null)
            .OrderBy(p => p.ObservedAt)
            .Select(p => new
            {
                p.ObservedAt,
                p.Latitude,
                p.Longitude,
                p.AltitudeM,
                p.SpeedMps,
                StationId = p.Detection!.Device.BaseStationId,
            })
            .ToListAsync(cancellationToken);

        if (points.Count < 3)
        {
            return;
        }

        var stationIds = points.Select(p => p.StationId).Distinct().ToList();
        var stations = await db
            .BaseStations.Where(s => stationIds.Contains(s.Id))
            .Select(s => new
            {
                s.Id,
                s.Latitude,
                s.Longitude,
            })
            .ToListAsync(cancellationToken);

        var from = points[0].ObservedAt.AddSeconds(-5);
        var to = points[^1].ObservedAt.AddSeconds(5);
        var otherDetections = await db
            .SensorDetections.Where(d =>
                stationIds.Contains(d.Device.BaseStationId)
                && d.Device.DeviceType != IotDeviceType.Radar
                && d.DetectedAt >= from
                && d.DetectedAt <= to
            )
            .Select(d => new
            {
                d.DetectedAt,
                d.BearingDeg,
                d.Raw,
                d.Device.BaseStationId,
            })
            .ToListAsync(cancellationToken);

        int acoustic = 0,
            visual = 0,
            thermal = 0,
            bird = 0;

        foreach (var d in otherDetections)
        {
            if (d.BearingDeg is not { } bearing)
            {
                continue;
            }

            var station = stations.First(s => s.Id == d.BaseStationId);
            var nearest = points.MinBy(p => Math.Abs((p.ObservedAt - d.DetectedAt).TotalSeconds))!;
            var expected = GeoMath.BearingDeg(
                station.Latitude,
                station.Longitude,
                nearest.Latitude,
                nearest.Longitude
            );

            if (GeoMath.AngleDifference(expected, bearing) > 15)
            {
                continue;
            }

            switch (ReadLabel(d.Raw))
            {
                case "drone_acoustic":
                    acoustic++;
                    break;
                case "drone_visual":
                    visual++;
                    break;
                case "thermal_drone":
                    thermal++;
                    break;
                case "bird_visual" or "thermal_bird":
                    bird++;
                    break;
            }
        }

        var minDistance = points.Min(p =>
            stations.Min(s => GeoMath.DistanceM(s.Latitude, s.Longitude, p.Latitude, p.Longitude))
        );

        var suggestion = await classifier.ClassifyTrackAsync(
            new TrackThreatInput(
                points[0].ObservedAt,
                points.Average(p => p.SpeedMps ?? 0),
                points.Max(p => p.AltitudeM ?? 0),
                minDistance,
                stationIds.Count,
                acoustic,
                visual,
                thermal,
                bird
            ),
            cancellationToken
        );

        var classification = new Classification
        {
            TrackedObjectId = trackId,
            ThreatLevel = (short)suggestion.Level,
            ObjectType = suggestion.ObjectType,
            Source = ClassificationSource.Ai,
            AiModelName = suggestion.ModelName,
            AiModelVersion = suggestion.ModelVersion,
            Confidence = (float)suggestion.Confidence,
            Justification = string.Join(" ", suggestion.Reasons),
        };
        db.Classifications.Add(classification);

        var track = await db.TrackedObjects.SingleAsync(t => t.Id == trackId, cancellationToken);
        track.CurrentThreatLevel = (short)suggestion.Level;
        track.ObjectType = suggestion.ObjectType;

        await db.SaveChangesAsync(cancellationToken);

        logger.LogInformation(
            "Klasyfikacja AI trasy {Id}: {Type}, poziom {Level} (pewność {Confidence:P0})",
            trackId,
            suggestion.ObjectType,
            suggestion.Level,
            suggestion.Confidence
        );

        await UpdateAlertsAsync(classification, actorId: null, cancellationToken);
        await tracking.NotifyTrackAsync(trackId);
    }

    public IQueryable<ClassificationDto> TrackClassificationsQuery(long trackId) =>
        db
            .Classifications.Where(c => c.TrackedObjectId == trackId)
            .OrderByDescending(c => c.CreatedAt)
            .Select(c => new ClassificationDto(
                c.Id,
                c.ThreatLevel,
                c.ObjectType,
                c.Source.ToString(),
                c.Confidence,
                c.AiModelName,
                c.Officer != null ? c.Officer.DisplayName : null,
                c.BasedOnAiId,
                c.Justification,
                c.CreatedAt
            ));

    private static string? ReadLabel(string? raw)
    {
        if (string.IsNullOrEmpty(raw))
            return null;
        try
        {
            using var doc = JsonDocument.Parse(raw);
            return doc.RootElement.TryGetProperty("Label", out var label)
                ? label.GetString()
                : null;
        }
        catch (JsonException)
        {
            return null;
        }
    }
}
