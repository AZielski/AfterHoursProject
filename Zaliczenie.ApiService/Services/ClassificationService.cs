using System.Text.Json;
using Microsoft.AspNetCore.Mvc;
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

public class ClassificationService(
    [FromServices] IClassificationRepository classificationRepository,
    [FromServices] IAuditLogRepository auditLogRepository,
    [FromServices] IAlertRepository alertRepository,
    [FromServices] ILogger<ClassificationService> logger,
    [FromServices] IReportRepository reportRepository,
    [FromServices] ITrackedObjectsRepository trackedObjectsRepository,
    [FromServices] IHubContext<ReportsHub, IReportsHubClient> hub,
    [FromServices] ITrackingService trackingService
) : IClassificationService
{
    private const int QueueSize = 200;

    public async Task<List<ClassificationQueueItemDto>> GetQueue(
        string state,
        string? source,
        CancellationToken cancellationToken
    )
    {
        var rows = await classificationRepository.GetQueue(
            reviewed: state == "reviewed",
            source,
            QueueSize,
            cancellationToken
        );

        return rows.Select(r => new ClassificationQueueItemDto(
                r.Id,
                r.ReportId is not null ? "report" : "track",
                r.ReportId,
                r.TrackedObjectId,
                r.AiLevel,
                r.AiConfidence,
                string.IsNullOrWhiteSpace(r.AiJustification) ? [] : [r.AiJustification],
                r.ReportDescription,
                r.ThumbnailMediaId,
                r.CreatedAt,
                r.OfficerLevel,
                r.OfficerJustification,
                r.OfficerName,
                r.ReviewedAt
            ))
            .ToList();
    }

    public async Task<(ReviewOutcome outcome, string? error)> Review(
        long id,
        OfficerReviewRequest request,
        CurrentUserService currentUser,
        CancellationToken cancellationToken
    )
    {
        var ai = await classificationRepository.GetAiById(id, cancellationToken);

        if (ai is null)
        {
            return (ReviewOutcome.NotFound, null);
        }

        var error = ClassificationRules.Validate(ai.ThreatLevel, request);

        if (error is not null)
        {
            return (ReviewOutcome.Invalid, error);
        }

        var me = await currentUser.GetOrCreateAsync(cancellationToken);
        var justification = request.Justification?.Trim();

        var review = new Classification
        {
            ReportId = ai.ReportId,
            TrackedObjectId = ai.TrackedObjectId,
            ThreatLevel = (short)request.Level,
            ObjectType = ai.ObjectType,
            Source = ClassificationSource.Officer,
            OfficerId = me.Id,
            BasedOnAiId = ai.Id,
            Justification = string.IsNullOrEmpty(justification) ? null : justification,
        };

        if (!await classificationRepository.TryAddOfficerReview(review, cancellationToken))
        {
            return (
                ReviewOutcome.AlreadyReviewed,
                "Ta klasyfikacja została już oceniona przez innego oficera."
            );
        }

        await auditLogRepository.AddAuditLog(
            new AuditLog
            {
                UserId = me.Id,
                Action = "classification.reviewed",
                EntityType = "classification",
                EntityId = id.ToString(),
                Details = JsonSerializer.Serialize(
                    new
                    {
                        aiLevel = ai.ThreatLevel,
                        officerLevel = request.Level,
                        request.Justification,
                    }
                ),
            },
            cancellationToken
        );

        await ApplyOfficerDecisionAsync(review, cancellationToken);
        await hub.Clients.All.ClassificationReviewed(id);

        return (ReviewOutcome.Reviewed, null);
    }

    private async Task ApplyOfficerDecisionAsync(
        Classification review,
        CancellationToken cancellationToken
    )
    {
        if (review.TrackedObjectId is long trackId)
        {
            var track = await trackedObjectsRepository.GetById(trackId, cancellationToken);
            track.CurrentThreatLevel = review.ThreatLevel;
            await trackedObjectsRepository.SaveChangesAsync(cancellationToken);
        }

        await UpdateAlertsAsync(review, review.OfficerId, cancellationToken);

        if (review.ReportId is long reportId)
        {
            await NotifyReportUpdatedAsync(reportId, cancellationToken);
        }
        else if (review.TrackedObjectId is long tracked)
        {
            await trackingService.NotifyTrackAsync(tracked);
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
}
