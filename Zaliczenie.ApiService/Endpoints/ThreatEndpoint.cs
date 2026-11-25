using System.Text.Json;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;
using Zaliczenie.ApiService.Auth;
using Zaliczenie.ApiService.Data;
using Zaliczenie.ApiService.Data.Entities;
using Zaliczenie.ApiService.Enums;
using Zaliczenie.ApiService.Threats;
using Zaliczenie.Contracts;

namespace Zaliczenie.ApiService.Endpoints;

public static class ThreatEndpoints
{
    public static IEndpointRouteBuilder MapThreatEndpoints(this IEndpointRouteBuilder app)
    {
        var panel = app.MapGroup("/panel")
            .RequireAuthorization(AuthPolicies.Panel)
            .AddEndpointFilter<ActiveUserFilter>();

        panel.MapGet(
            "/reports/{id:long}/classifications",
            async (long id, ThreatAssessmentService threats, CancellationToken ct) =>
                TypedResults.Ok(await threats.ClassificationsQuery(id).ToListAsync(ct))
        );

        panel
            .MapPost("/reports/{id:long}/classifications", ClassifyAsync)
            .RequireAuthorization(AuthPolicies.Officer);

        panel.MapGet(
            "/alerts",
            async (
                bool? openOnly,
                ThreatAssessmentService threats,
                AppDbContext db,
                CancellationToken ct
            ) =>
            {
                var query = db.Alerts.AsQueryable();
                if (openOnly ?? true)
                    query = query.Where(a =>
                        a.Status == AlertStatus.New || a.Status == AlertStatus.Acknowledged
                    );

                return TypedResults.Ok(
                    await threats
                        .AlertsQuery(query.OrderByDescending(a => a.CreatedAt).Take(100))
                        .ToListAsync(ct)
                );
            }
        );

        panel.MapPost("/alerts/{id:long}/acknowledge", AcknowledgeAsync);

        panel
            .MapPost("/alerts/{id:long}/resolve", ResolveAsync)
            .RequireAuthorization(AuthPolicies.Officer);

        return app;
    }

    private static async Task<IResult> ClassifyAsync(
        long id,
        ClassifyReportRequest request,
        ThreatAssessmentService threats,
        CurrentUserService currentUser,
        AppDbContext db,
        CancellationToken cancellationToken
    )
    {
        if (request.ThreatLevel is < 0 or > 4)
        {
            return Rejected("Poziom zagrożenia musi być w zakresie 0-4.");
        }

        if (string.IsNullOrWhiteSpace(request.Justification))
        {
            return Rejected("Ocena wymaga uzasadnienia.");
        }

        if (
            request.BasedOnAiId is { } aiId
            && !await db.Classifications.AnyAsync(
                c => c.Id == aiId && c.ReportId == id && c.Source == ClassificationSource.Ai,
                cancellationToken
            )
        )
        {
            return Rejected("Wskazana sugestia AI nie dotyczy tego zgłoszenia.");
        }

        var me = await currentUser.GetOrCreateAsync(cancellationToken);
        var result = await threats.ClassifyByOfficerAsync(id, request, me, cancellationToken);

        return result is null ? Results.NotFound() : Results.Ok(result);
    }

    private static async Task<IResult> AcknowledgeAsync(
        long id,
        ThreatAssessmentService threats,
        CurrentUserService currentUser,
        AppDbContext db,
        CancellationToken cancellationToken
    )
    {
        var alert = await db.Alerts.SingleOrDefaultAsync(a => a.Id == id, cancellationToken);

        if (alert is null)
        {
            return Results.NotFound();
        }

        if (alert.Status != AlertStatus.New)
        {
            return Rejected(
                "Alert został już przyjęty albo zamknięty.",
                StatusCodes.Status409Conflict
            );
        }

        var me = await currentUser.GetOrCreateAsync(cancellationToken);
        alert.Status = AlertStatus.Acknowledged;
        alert.AcknowledgedById = me.Id;
        alert.AcknowledgedAt = DateTime.UtcNow;

        db.AuditLog.Add(
            new AuditLog
            {
                UserId = me.Id,
                Action = "acknowledge_alert",
                EntityType = "alert",
                EntityId = id.ToString(),
            }
        );

        await db.SaveChangesAsync(cancellationToken);

        await threats.NotifyAlertAsync(id, raised: false);
        return TypedResults.NoContent();
    }

    private static async Task<IResult> ResolveAsync(
        long id,
        ResolveAlertRequest request,
        ThreatAssessmentService threats,
        CurrentUserService currentUser,
        AppDbContext db,
        CancellationToken cancellationToken
    )
    {
        var alert = await db.Alerts.SingleOrDefaultAsync(a => a.Id == id, cancellationToken);

        if (alert is null)
        {
            return Results.NotFound();
        }

        if (alert.Status is AlertStatus.Resolved or AlertStatus.FalseAlarm)
        {
            return Rejected("Alert jest już zamknięty.", StatusCodes.Status409Conflict);
        }

        var me = await currentUser.GetOrCreateAsync(cancellationToken);
        alert.Status = request.FalseAlarm ? AlertStatus.FalseAlarm : AlertStatus.Resolved;
        alert.ResolvedAt = DateTime.UtcNow;
        alert.AcknowledgedById ??= me.Id;
        alert.AcknowledgedAt ??= DateTime.UtcNow;
        db.AuditLog.Add(
            new AuditLog
            {
                UserId = me.Id,
                Action = "resolve_alert",
                EntityType = "alert",
                EntityId = id.ToString(),
                Details = JsonSerializer.Serialize(new { request.FalseAlarm }),
            }
        );
        await db.SaveChangesAsync(cancellationToken);

        await threats.NotifyAlertAsync(id, raised: false);
        return TypedResults.NoContent();
    }

    private static ProblemHttpResult Rejected(
        string detail,
        int statusCode = StatusCodes.Status400BadRequest
    ) => TypedResults.Problem(title: "Operacja odrzucona", detail: detail, statusCode: statusCode);
}
