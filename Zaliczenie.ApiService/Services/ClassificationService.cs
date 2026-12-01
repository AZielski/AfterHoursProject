using System.Text.Json;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.SignalR;
using Zaliczenie.ApiService.Auth;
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

        return rows.ToQueueItemDto();
    }

    public async Task<ReviewOutcome> Review(
        long id,
        OfficerReviewRequest request,
        CurrentUserService currentUser,
        CancellationToken cancellationToken
    )
    {
        var ai = await classificationRepository.GetAiById(id, cancellationToken);

        if (ai is null)
        {
            return ReviewOutcome.NotFound;
        }

        var error = ClassificationRules.Validate(ai.ThreatLevel, request);

        if (error is not null)
        {
            return ReviewOutcome.Invalid;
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
            return ReviewOutcome.AlreadyReviewed;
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

        return ReviewOutcome.Reviewed;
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
            await trackingService.NotifyTrackAsync(tracked, cancellationToken);
        }
    }

    private async Task NotifyReportUpdatedAsync(long reportId, CancellationToken cancellationToken)
    {
        try
        {
            var reports = await reportRepository.GetForPanel(500);
            var mapped = await reports.ToPanelReportDto(
                classificationRepository,
                cancellationToken
            );
            await hub.Clients.All.ReportUpdated(mapped.First(x => x.Id == reportId));
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Could not inform about report update {Id}", reportId);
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
                    "ALERT {AlertId}: report {ReportId}, level {Level}",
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
            logger.LogWarning(ex, "Could not inform about alert {Id}", alertId);
        }
    }
}
