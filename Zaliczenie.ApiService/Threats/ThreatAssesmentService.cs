using System.Text.Json;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;
using Zaliczenie.ApiService.Data;
using Zaliczenie.ApiService.Data.Entities;
using Zaliczenie.ApiService.Enums;
using Zaliczenie.ApiService.Hubs;
using Zaliczenie.ApiService.Hubs.Interfaces;
using Zaliczenie.ApiService.Threats.Interfaces;
using Zaliczenie.Contracts;

namespace Zaliczenie.ApiService.Threats;

public class ThreatAssessmentService(
    AppDbContext db,
    IThreatClassifier classifier,
    IHubContext<ReportsHub, IReportsHubClient> hub,
    ILogger<ThreatAssessmentService> logger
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

        var suggestion = await classifier.ClassifyAsync(
            new ThreatInput(
                report.Description,
                report.ReportedAt,
                report.HasVideo,
                ReadMockFlag(report.DeviceInfo),
                witnesses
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
        var openAlert = await db
            .Alerts.Where(a =>
                a.Classification.ReportId == classification.ReportId
                && (a.Status == AlertStatus.New || a.Status == AlertStatus.Acknowledged)
            )
            .FirstOrDefaultAsync(cancellationToken);

        if (classification.ThreatLevel >= ThreatScale.AlertThreshold)
        {
            if (openAlert is null)
            {
                var alert = new Alert
                {
                    ClassificationId = classification.Id,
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

    public IQueryable<AlertDto> AlertsQuery(IQueryable<Alert> alerts) =>
        alerts.Select(a => new AlertDto(
            a.Id,
            a.Classification.ReportId,
            a.ThreatLevel,
            a.Status.ToString(),
            a.CreatedAt,
            a.Classification.Source.ToString(),
            a.AcknowledgedBy != null ? a.AcknowledgedBy.DisplayName : null,
            a.Classification.Report != null ? a.Classification.Report.Latitude : null,
            a.Classification.Report != null ? a.Classification.Report.Longitude : null
        ));

    public async Task NotifyAlertAsync(long alertId, bool raised)
    {
        try
        {
            var dto = await AlertsQuery(db.Alerts.Where(a => a.Id == alertId)).SingleAsync();
            if (raised)
                await hub.Clients.All.AlertRaised(dto);
            else
                await hub.Clients.All.AlertUpdated(dto);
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
            var dto = (
                await PanelReportQueries.LoadAsync(
                    db,
                    db.Reports.Where(r => r.Id == reportId),
                    CancellationToken.None
                )
            ).Single();
            await hub.Clients.All.ReportUpdated(dto);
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
            return false;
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
}
