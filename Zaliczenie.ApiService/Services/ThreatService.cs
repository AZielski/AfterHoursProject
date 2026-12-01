using System.Text.Json;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;
using Zaliczenie.ApiService.Auth;
using Zaliczenie.ApiService.Data;
using Zaliczenie.ApiService.Data.Entities;
using Zaliczenie.ApiService.Enums;
using Zaliczenie.ApiService.Hubs;
using Zaliczenie.ApiService.Hubs.Interfaces;
using Zaliczenie.ApiService.Repositories.Interfaces;
using Zaliczenie.ApiService.Services.Interfaces;
using Zaliczenie.ApiService.Threats;
using Zaliczenie.ApiService.Threats.Data;
using Zaliczenie.ApiService.Threats.Interfaces;
using Zaliczenie.Contracts;

namespace Zaliczenie.ApiService.Services;

public class ThreatService(
    [FromServices] AppDbContext db,
    [FromServices] IClassificationRepository classificationRepository,
    [FromServices] CurrentUserService currentUserService,
    [FromServices] IAuditLogRepository auditLogRepository,
    [FromServices] IAlertRepository alertRepository,
    [FromServices] IReportRepository reportRepository,
    [FromServices] ITrackedObjectsRepository trackedObjectsRepository,
    [FromServices] IThreatClassifier classifier,
    [FromServices] ITrackingService tracking,
    [FromServices] IHubContext<ReportsHub, IReportsHubClient> hub,
    [FromServices] ILogger<ThreatService> logger
) : IThreatService
{
    public async Task<(ThreatOutcome Outcome, string? Error)> AcknowledgeAlert(
        long id,
        CancellationToken cancellationToken
    )
    {
        var alert = await alertRepository.GetById(id, cancellationToken);

        if (alert is null)
        {
            return (ThreatOutcome.NotFound, null);
        }

        if (alert.Status != AlertStatus.New)
        {
            return (ThreatOutcome.Conflict, "Alert został już przyjęty albo zamknięty.");
        }

        var me = await currentUserService.GetOrCreateAsync(cancellationToken);

        alert.Status = AlertStatus.Acknowledged;
        alert.AcknowledgedById = me.Id;
        alert.AcknowledgedAt = DateTime.UtcNow;

        // Saves the alert change together with the audit entry (same DbContext).
        await auditLogRepository.AddAuditLog(
            new AuditLog
            {
                UserId = me.Id,
                Action = "acknowledge_alert",
                EntityType = "alert",
                EntityId = id.ToString(),
            },
            cancellationToken
        );

        await NotifyAlertAsync(id, false, cancellationToken);
        return (ThreatOutcome.Ok, null);
    }

    public async Task<List<AlertDto>> GetAlerts(bool? openOnly, CancellationToken cancellationToken)
    {
        return await alertRepository.GetDtos(openOnly ?? true, cancellationToken);
    }

    public async Task<List<ClassificationDto>> GetClassifications(
        long reportId,
        CancellationToken cancellationToken
    )
    {
        return await classificationRepository.ReportClassifications(reportId, cancellationToken);
    }

    public async Task<(ThreatOutcome Outcome, string? Error)> Resolve(
        long id,
        ResolveAlertRequest request,
        CancellationToken cancellationToken
    )
    {
        var alert = await alertRepository.GetById(id, cancellationToken);

        if (alert is null)
        {
            return (ThreatOutcome.NotFound, null);
        }

        if (alert.Status is AlertStatus.Resolved or AlertStatus.FalseAlarm)
        {
            return (ThreatOutcome.Conflict, "Alert jest już zamknięty.");
        }

        var me = await currentUserService.GetOrCreateAsync(cancellationToken);

        alert.Status = request.FalseAlarm ? AlertStatus.FalseAlarm : AlertStatus.Resolved;
        alert.ResolvedAt = DateTime.UtcNow;
        alert.AcknowledgedById ??= me.Id;
        alert.AcknowledgedAt ??= DateTime.UtcNow;

        await auditLogRepository.AddAuditLog(
            new AuditLog
            {
                UserId = me.Id,
                Action = "resolve_alert",
                EntityType = "alert",
                EntityId = id.ToString(),
                Details = JsonSerializer.Serialize(new { request.FalseAlarm }),
            },
            cancellationToken
        );

        await NotifyAlertAsync(id, false, cancellationToken);
        return (ThreatOutcome.Ok, null);
    }

    public async Task<(
        ThreatOutcome Outcome,
        ClassificationDto? Result,
        string? Error
    )> SetClassification(
        long reportId,
        ClassifyReportRequest request,
        CancellationToken cancellationToken
    )
    {
        if (request.ThreatLevel is < ThreatScale.Min or > ThreatScale.Max)
        {
            return (ThreatOutcome.Invalid, null, "Poziom zagrożenia musi być w zakresie 0-4.");
        }

        if (string.IsNullOrWhiteSpace(request.Justification))
        {
            return (ThreatOutcome.Invalid, null, "Ocena wymaga uzasadnienia.");
        }

        if (!await reportRepository.Any(reportId, cancellationToken))
        {
            return (ThreatOutcome.NotFound, null, null);
        }

        if (
            request.BasedOnAiId is { } aiId
            && !await classificationRepository.AnyAsync(reportId, aiId, cancellationToken)
        )
        {
            return (
                ThreatOutcome.Invalid,
                null,
                "Wskazana sugestia AI nie dotyczy tego zgłoszenia."
            );
        }

        var me = await currentUserService.GetOrCreateAsync(cancellationToken);

        var classification = new Classification
        {
            ReportId = reportId,
            ThreatLevel = (short)request.ThreatLevel,
            ObjectType = request.ObjectType,
            Source = ClassificationSource.Officer,
            OfficerId = me.Id,
            BasedOnAiId = request.BasedOnAiId,
            Justification = request.Justification.Trim(),
        };

        await classificationRepository.Add(classification, cancellationToken);

        await auditLogRepository.AddAuditLog(
            new AuditLog
            {
                UserId = me.Id,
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
            },
            cancellationToken
        );

        await UpdateAlertsAsync(classification, me.Id, cancellationToken);
        await NotifyReportUpdatedAsync(reportId, cancellationToken);

        var dto = new ClassificationDto(
            classification.Id,
            classification.ThreatLevel,
            classification.ObjectType,
            classification.Source.ToString(),
            classification.Confidence,
            classification.AiModelName,
            me.DisplayName,
            classification.BasedOnAiId,
            classification.Justification,
            classification.CreatedAt
        );

        return (ThreatOutcome.Ok, dto, null);
    }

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

        await classificationRepository.Add(classification, cancellationToken);

        logger.LogInformation(
            "Klasyfikacja AI: zgłoszenie {Id} → poziom {Level} (pewność {Confidence:P0})",
            reportId,
            suggestion.Level,
            suggestion.Confidence
        );

        await UpdateAlertsAsync(classification, actorId: null, cancellationToken);
        await NotifyReportUpdatedAsync(reportId, cancellationToken);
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

        var track = await trackedObjectsRepository.GetById(trackId, cancellationToken);
        track.CurrentThreatLevel = (short)suggestion.Level;
        track.ObjectType = suggestion.ObjectType;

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

        // Add() saves the context, so the track update goes in the same SaveChanges.
        await classificationRepository.Add(classification, cancellationToken);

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

    private async Task UpdateAlertsAsync(
        Classification classification,
        Guid? actorId,
        CancellationToken cancellationToken
    )
    {
        var open = await alertRepository.GetOpen(cancellationToken);

        open = classification.ReportId is { } reportId
            ? open.Where(a => a.Classification.ReportId == reportId)
            : open.Where(a =>
                (a.TrackedObjectId ?? a.Classification.TrackedObjectId)
                == classification.TrackedObjectId
            );

        var openAlert = open.FirstOrDefault();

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

                await alertRepository.Add(alert, cancellationToken);

                logger.LogWarning(
                    "ALERT {AlertId}: zgłoszenie {ReportId}, poziom {Level}",
                    alert.Id,
                    classification.ReportId,
                    classification.ThreatLevel
                );

                await NotifyAlertAsync(alert.Id, true, cancellationToken);
            }
            else if (classification.ThreatLevel > openAlert.ThreatLevel)
            {
                openAlert.ThreatLevel = classification.ThreatLevel;
                openAlert.ClassificationId = classification.Id;
                await alertRepository.SaveChangesAsync(cancellationToken);
                await NotifyAlertAsync(openAlert.Id, true, cancellationToken);
            }
        }
        else if (openAlert is not null && classification.Source == ClassificationSource.Officer)
        {
            openAlert.Status =
                classification.ThreatLevel == 0 ? AlertStatus.FalseAlarm : AlertStatus.Resolved;
            openAlert.ResolvedAt = DateTime.UtcNow;
            openAlert.AcknowledgedById ??= actorId;
            await alertRepository.SaveChangesAsync(cancellationToken);
            await NotifyAlertAsync(openAlert.Id, false, cancellationToken);
        }
    }

    private async Task NotifyAlertAsync(
        long alertId,
        bool raised,
        CancellationToken cancellationToken
    )
    {
        try
        {
            var dto = await alertRepository.GetDto(alertId, cancellationToken);

            if (dto is null)
            {
                return;
            }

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

    private async Task NotifyReportUpdatedAsync(long reportId, CancellationToken cancellationToken)
    {
        try
        {
            var dto = await reportRepository.GetForPanel(500);
            IEnumerable<Classification> classifications =
                await classificationRepository.GetForReportId(
                    [.. dto.Select(r => r.Id)],
                    cancellationToken
                );

            var mapped = dto.Select(x => new PanelReportDto(
                x.Id,
                x.ReportedAt,
                x.ReceivedAt,
                x.Status.ToString(),
                x.Latitude,
                x.Longitude,
                x.GpsAccuracyM,
                x.Description,
                x.Reporter.DisplayName,
                x.MediaFiles.Count,
                [
                    .. ReportStatusTransitions
                        .AllowedFrom(x.Status)
                        .Select(status => status.ToString()),
                ],
                [
                    .. x
                        .MediaFiles.OrderBy(m => m.Id)
                        .Select(media => new MediaInfoDto(
                            media.Id,
                            media.MediaType.ToString(),
                            media.MimeType,
                            media.SizeBytes,
                            media.DurationS
                        )),
                ],
                x.Incident?.ThreatLevel,
                classifications
                    .FirstOrDefault(classification => classification.ReportId == reportId)
                    ?.Source.ToString()
            ));

            await hub.Clients.All.ReportUpdated(mapped.First(x => x.Id == reportId));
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

    private static string? ReadLabel(string? raw)
    {
        if (string.IsNullOrEmpty(raw))
        {
            return null;
        }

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
