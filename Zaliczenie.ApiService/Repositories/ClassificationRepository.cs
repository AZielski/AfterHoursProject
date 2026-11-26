using Microsoft.EntityFrameworkCore;
using Zaliczenie.ApiService.Data;
using Zaliczenie.ApiService.Data.Entities;
using Zaliczenie.ApiService.Dto;
using Zaliczenie.ApiService.Enums;
using Zaliczenie.ApiService.Repositories.Interfaces;

namespace Zaliczenie.ApiService.Repositories;

public class ClassificationRepository(AppDbContext ctx)
    : RepositoryBase<Classification>(ctx),
        IClassificationRepository
{
    public async Task<Classification?> GetForPanelReport(
        long reportId,
        CancellationToken cancellationToken
    )
    {
        return await Table
            .Where(c => c.ReportId == reportId)
            .OrderByDescending(c => c.Source == ClassificationSource.Officer)
            .ThenByDescending(c => c.CreatedAt)
            .FirstOrDefaultAsync(cancellationToken);
    }

    public async Task<IEnumerable<Classification>> GetForReportId(
        List<long> enumerable,
        CancellationToken cancellationToken
    )
    {
        return await Table
            .Where(c => enumerable.Contains(c.ReportId ?? -1))
            .OrderByDescending(c => c.Source == ClassificationSource.Officer)
            .ThenByDescending(c => c.CreatedAt)
            .ToListAsync(cancellationToken);
    }

    public async Task<List<ClassificationLevelsDto>> GetLevels(
        DateTime from,
        CancellationToken cancellationToken
    )
    {
        return await Table
            .Where(c => c.CreatedAt >= from)
            .GroupBy(c => c.ThreatLevel)
            .Select(g => new ClassificationLevelsDto(g.Key, g.Count()))
            .ToListAsync(cancellationToken);
    }

    public async Task<int> GetReviewedCount(CancellationToken cancellationToken)
    {
        return await Table.CountAsync(c => c.OfficerId != null, cancellationToken);
    }
}
