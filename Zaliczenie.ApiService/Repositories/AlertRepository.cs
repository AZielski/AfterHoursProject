using Microsoft.EntityFrameworkCore;
using Zaliczenie.ApiService.Data;
using Zaliczenie.ApiService.Data.Entities;
using Zaliczenie.ApiService.Enums;
using Zaliczenie.ApiService.Repositories.Interfaces;
using Zaliczenie.Contracts;

namespace Zaliczenie.ApiService.Repositories;

public class AlertRepository(AppDbContext ctx) : RepositoryBase<Alert>(ctx), IAlertRepository
{
    public async Task<Alert?> GetById(long alertId, CancellationToken cancellationToken)
    {
        return await Table.Where(x => x.Id == alertId).SingleOrDefaultAsync(cancellationToken);
    }

    public async Task<AlertDto?> GetDto(long alertId, CancellationToken cancellationToken)
    {
        return await ToDto(Table.Where(a => a.Id == alertId))
            .SingleOrDefaultAsync(cancellationToken);
    }

    public async Task<List<AlertDto>> GetDtos(bool openOnly, CancellationToken cancellationToken)
    {
        var query = Table.AsQueryable();

        if (openOnly)
        {
            query = query.Where(a =>
                a.Status == AlertStatus.New || a.Status == AlertStatus.Acknowledged
            );
        }

        return await ToDto(query.OrderByDescending(a => a.CreatedAt).Take(100))
            .ToListAsync(cancellationToken);
    }

    public async Task<int> GetOngoingCount(CancellationToken cancellationToken)
    {
        return await Table.CountAsync(a => a.ResolvedAt == null, cancellationToken);
    }

    public async Task<IEnumerable<Alert>> GetOpen(CancellationToken cancellationToken)
    {
        // Callers filter on a.Classification.ReportId / TrackedObjectId in memory,
        // so the classification has to be loaded.
        return await Table
            .Include(a => a.Classification)
            .Where(a => a.Status == AlertStatus.New || a.Status == AlertStatus.Acknowledged)
            .ToListAsync(cancellationToken);
    }

    public async Task<int> GetUnpickedCount(CancellationToken cancellationToken)
    {
        return await Table.CountAsync(
            a => a.ResolvedAt == null && a.AcknowledgedAt == null,
            cancellationToken
        );
    }

    private static IQueryable<AlertDto> ToDto(IQueryable<Alert> alerts) =>
        alerts.Select(a => new AlertDto(
            a.Id,
            a.Classification.ReportId,
            a.ThreatLevel,
            a.Status.ToString(),
            a.CreatedAt,
            a.Classification.Source.ToString(),
            a.AcknowledgedBy != null ? a.AcknowledgedBy.DisplayName : null,
            a.Classification.Report != null
                ? a.Classification.Report.Latitude
                : a
                    .Classification.TrackedObject!.TrackPoints.OrderByDescending(p => p.ObservedAt)
                    .Select(p => (double?)p.Latitude)
                    .FirstOrDefault(),
            a.Classification.Report != null
                ? a.Classification.Report.Longitude
                : a
                    .Classification.TrackedObject!.TrackPoints.OrderByDescending(p => p.ObservedAt)
                    .Select(p => (double?)p.Longitude)
                    .FirstOrDefault(),
            a.TrackedObjectId ?? a.Classification.TrackedObjectId
        ));
}
