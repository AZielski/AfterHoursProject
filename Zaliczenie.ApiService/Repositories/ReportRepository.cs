using Microsoft.EntityFrameworkCore;
using Zaliczenie.ApiService.Data;
using Zaliczenie.ApiService.Data.Entities;
using Zaliczenie.ApiService.Dto;
using Zaliczenie.ApiService.Enums;
using Zaliczenie.ApiService.Repositories.Interfaces;
using Zaliczenie.Contracts;

namespace Zaliczenie.ApiService.Repositories;

public class ReportRepository(AppDbContext ctx) : RepositoryBase<Report>(ctx), IReportRepository
{
    public async Task<IEnumerable<ReportSummaryDto>> GetMine(
        Guid myId,
        CancellationToken cancellationToken
    )
    {
        return await Table
            .Where(r => r.ReporterId == myId)
            .OrderByDescending(r => r.ReportedAt)
            .Take(100)
            .Select(r => new ReportSummaryDto(
                r.Id,
                r.ReportedAt,
                r.Status.ToString(),
                r.Latitude,
                r.Longitude,
                r.Description
            ))
            .ToListAsync(cancellationToken);
    }

    public async Task<ReportDetailsDto?> GetDetails(
        long reportId,
        Guid myId,
        CancellationToken cancellationToken
    )
    {
        return await Table
            .Where(r => r.Id == reportId && r.ReporterId == myId)
            .Select(r => new ReportDetailsDto(
                r.Id,
                r.ReportedAt,
                r.ReceivedAt,
                r.Status.ToString(),
                r.Latitude,
                r.Longitude,
                r.GpsAccuracyM,
                r.Description,
                r.StatusHistory.OrderByDescending(h => h.ChangedAt)
                    .Select(h => new StatusHistoryEntryDto(
                        h.NewStatus.ToString(),
                        h.ChangedAt,
                        h.Comment
                    ))
                    .ToList(),
                r.MediaFiles.OrderBy(m => m.Id)
                    .Select(m => new MediaInfoDto(
                        m.Id,
                        m.MediaType.ToString(),
                        m.MimeType,
                        m.SizeBytes,
                        m.DurationS
                    ))
                    .ToList()
            ))
            .SingleOrDefaultAsync(cancellationToken);
    }

    public async Task<IEnumerable<Report>> GetForPanel(int take)
    {
        return await Table
            .AsNoTracking()
            .Include(r => r.Reporter)
            .Include(r => r.MediaFiles)
            .OrderByDescending(r => r.ReceivedAt)
            .Take(take)
            .ToListAsync();
    }

    public async Task<Report> Add(Report toAdd)
    {
        await base.Add(toAdd, CancellationToken.None);
        return toAdd;
    }

    public async Task<Report?> GetDuplicate(
        Guid id,
        Guid clientReportId,
        CancellationToken cancellationToken
    )
    {
        return await Table
            .Where(r => r.ReporterId == id && r.ClientReportId == clientReportId)
            .FirstOrDefaultAsync(cancellationToken);
    }

    public async Task<Report?> GetById(long id, CancellationToken cancellationToken)
    {
        return await Table.SingleOrDefaultAsync(x => x.Id == id, cancellationToken);
    }

    public async Task<int> GetPendingCount(CancellationToken cancellationToken)
    {
        return await Table.CountAsync(
            r => r.Status == ReportStatus.New || r.Status == ReportStatus.UnderReview,
            cancellationToken
        );
    }

    public async Task<List<PerHourReportsDto>> GetPerHourReports(
        DateTime from,
        CancellationToken cancellationToken
    )
    {
        return await Table
            .Where(r => r.ReportedAt >= from)
            .GroupBy(r => new { r.ReportedAt.Date, r.ReportedAt.Hour })
            .Select(g => new PerHourReportsDto(g.Key.Date, g.Key.Hour, g.Count()))
            .ToListAsync(cancellationToken);
    }

    public async Task<IEnumerable<ByStatusReportsDto>> GetByStatus(
        CancellationToken cancellationToken
    )
    {
        return await Table
            .GroupBy(r => r.Status)
            .Select(g => new ByStatusReportsDto(g.Key, g.Count()))
            .ToListAsync(cancellationToken);
    }

    public async Task<List<double>> GetDecisionTimeInMinutes(
        DateTime from,
        CancellationToken cancellationToken
    )
    {
        // Czas od przyjęcia zgłoszenia do pierwszej zmiany statusu przez operatora/oficera
        // (wpis systemowy przy utworzeniu nie ma ChangedById, więc się nie liczy).
        var rows = await Table
            .Where(r => r.ReceivedAt >= from)
            .Select(r => new
            {
                r.ReceivedAt,
                FirstDecisionAt = r
                    .StatusHistory.Where(h => h.ChangedById != null)
                    .Min(h => (DateTime?)h.ChangedAt),
            })
            .Where(x => x.FirstDecisionAt != null)
            .ToListAsync(cancellationToken);

        return [.. rows.Select(x => (x.FirstDecisionAt!.Value - x.ReceivedAt).TotalMinutes)];
    }

    public async Task<bool> Any(long reportId, CancellationToken cancellationToken)
    {
        return await Table.AnyAsync(r => r.Id == reportId, cancellationToken);
    }
}
