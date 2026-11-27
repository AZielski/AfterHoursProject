using System.Text.Json;
using Microsoft.AspNetCore.SignalR;
using Zaliczenie.ApiService.Auth;
using Zaliczenie.ApiService.Data.Entities;
using Zaliczenie.ApiService.Enums;
using Zaliczenie.ApiService.Hubs;
using Zaliczenie.ApiService.Hubs.Interfaces;
using Zaliczenie.ApiService.Repositories.Interfaces;
using Zaliczenie.ApiService.Services.Interfaces;
using Zaliczenie.ApiService.Threats;
using Zaliczenie.Contracts;

namespace Zaliczenie.ApiService.Services;

public class ClassificationService(
    IClassificationRepository classificationRepository,
    IAuditLogRepository auditLogRepository,
    ThreatAssessmentService threats,
    IHubContext<ReportsHub, IReportsHubClient> hubContext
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

        await threats.ApplyOfficerDecisionAsync(review, cancellationToken);
        await hubContext.Clients.All.ClassificationReviewed(id);

        return (ReviewOutcome.Reviewed, null);
    }
}
