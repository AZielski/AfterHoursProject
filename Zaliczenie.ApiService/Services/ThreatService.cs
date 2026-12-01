using System.Text.Json;
using Microsoft.AspNetCore.SignalR;
using Zaliczenie.ApiService.Auth;
using Zaliczenie.ApiService.Data;
using Zaliczenie.ApiService.Data.Entities;
using Zaliczenie.ApiService.Enums;
using Zaliczenie.ApiService.Hubs;
using Zaliczenie.ApiService.Hubs.Interfaces;
using Zaliczenie.ApiService.Repositories.Interfaces;
using Zaliczenie.ApiService.Services.Interfaces;
using Zaliczenie.Contracts;

namespace Zaliczenie.ApiService.Services;

public class ThreatService(
    IClassificationRepository classificationRepository,
    CurrentUserService currentUserService,
    IAuditLogRepository auditLogRepository,
    IAlertRepository alertRepository,
    IReportRepository reportRepository,
    IHubContext<ReportsHub, IReportsHubClient> hub,
    ILogger<ThreatService> logger
) : IThreatService
{
    public async Task<string?> AcknowledgeAlert(long id, CancellationToken cancellationToken)
    {
        var alert = await alertRepository.GetById(id, cancellationToken);

        if (alert is null)
        {
            return "Not found";
        }

        if (alert.Status != AlertStatus.New)
        {
            return "Alert został już przyjęty albo zamknięty.";
        }

        var me = await currentUserService.GetOrCreateAsync(cancellationToken);

        alert.Status = AlertStatus.Acknowledged;
        alert.AcknowledgedById = me.Id;
        alert.AcknowledgedAt = DateTime.UtcNow;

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
        return null;
    }

    public async Task<List<AlertDto>> GetAlerts(bool? openOnly, CancellationToken cancellationToken)
    {
        return await alertRepository.GetDtos(openOnly ?? true, cancellationToken);
    }

    public async Task<List<ClassificationDto>> GetClassifications(
        long id,
        CancellationToken cancellationToken
    )
    {
        var classifications = await classificationRepository.GetById(id, cancellationToken);

        return classifications
            .OrderByDescending(c => c.CreatedAt)
            .Select(c => new ClassificationDto(
                c.Id,
                c.ThreatLevel,
                c.ObjectType,
                c.Source.ToString(),
                c.Confidence,
                c.AiModelName,
                c.Officer?.DisplayName,
                c.BasedOnAi,
                c.Justification,
                c.CreatedAt
            ));
    }

    public async Task<string?> Resolve(
        long id,
        ResolveAlertRequest request,
        CancellationToken cancellationToken
    )
    {
        var alert = await alertRepository.GetById(id, cancellationToken);

        if (alert is null)
        {
            return "Not found";
        }

        if (alert.Status is AlertStatus.Resolved or AlertStatus.FalseAlarm)
        {
            return "Alert jest już zamknięty.";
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
        return null;
    }

    public async Task<(ClassificationDto?, string message)> SetClassification(
        long id,
        ClassifyReportRequest request,
        CancellationToken cancellationToken
    )
    {
        if (request.ThreatLevel is < 0 or > 4)
        {
            return new(null, "Poziom zagrożenia musi być w zakresie 0-4.");
        }

        if (string.IsNullOrWhiteSpace(request.Justification))
        {
            return new(null, "Ocena wymaga uzasadnienia.");
        }

        if (
            request.BasedOnAiId is { } aiId
            && !await classificationRepository.AnyAsync(id, aiId, cancellationToken)
        )
        {
            return new(null, "Wskazana sugestia AI nie dotyczy tego zgłoszenia.");
        }

        var me = await currentUserService.GetOrCreateAsync(cancellationToken);
        var result = await ClassifyByOfficerAsync(id, request, me, cancellationToken);

        if (!await reportRepository.Any(id, cancellationToken))
        {
            return (null, "Not found");
        }

        var classification = new Classification
        {
            ReportId = id,
            ThreatLevel = (short)request.ThreatLevel,
            ObjectType = request.ObjectType,
            Source = ClassificationSource.Officer,
            OfficerId = me.Id,
            BasedOnAiId = request.BasedOnAiId,
            Justification = request.Justification.Trim(),
        };

        await classificationRepository.Add(classification, cancellationToken);

        var auditLog = new AuditLog
        {
            UserId = me.Id,
            Action = "classify_report",
            EntityType = "report",
            EntityId = id.ToString(),
            Details = JsonSerializer.Serialize(
                new
                {
                    level = request.ThreatLevel,
                    request.BasedOnAiId,
                    request.Justification,
                }
            ),
        };

        await auditLogRepository.AddAuditLog(auditLog, cancellationToken);
        await UpdateAlertsAsync(classification, me.Id, cancellationToken);
        await NotifyReportUpdatedAsync(id, cancellationToken);

        return result is null
            ? (null, "Not found")
            : new(
                new ClassificationDto(
                    classification.Id,
                    classification.ThreatLevel,
                    classification.ObjectType,
                    classification.Source.ToString(),
                    classification.Confidence,
                    classification.AiModelName,
                    classification.Officer?.DisplayName,
                    classification.BasedOnAi,
                    classification.Justification,
                    classification.CreatedAt
                ),
                null
            );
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

    private async Task<ClassificationDto?> ClassifyByOfficerAsync(
        long reportId,
        ClassifyReportRequest request,
        User officer,
        CancellationToken cancellationToken
    )
    {
        if (!await reportRepository.Any(reportId, cancellationToken))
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

        await classificationRepository.Add(classification, cancellationToken);

        var auditLog = new AuditLog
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
        };

        await auditLogRepository.AddAuditLog(auditLog, cancellationToken);
        await UpdateAlertsAsync(classification, officer.Id, cancellationToken);
        await NotifyReportUpdatedAsync(reportId, cancellationToken);

        return new ClassificationDto(
            classification.Id,
            classification.ThreatLevel,
            classification.ObjectType,
            classification.Source.ToString(),
            classification.Confidence,
            classification.AiModelName,
            classification.Officer?.DisplayName,
            classification.BasedOnAi,
            classification.Justification,
            classification.CreatedAt
        );
    }
}
