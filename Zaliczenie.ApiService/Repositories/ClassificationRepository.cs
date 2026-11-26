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

    /// <summary>
    /// Oceny oficera wystawione na podstawie sugestii AI od <paramref name="from"/>:
    /// ile ich jest i w ilu oficer potwierdził poziom zaproponowany przez AI.
    /// </summary>
    public async Task<(int Total, int Agreed)> GetAiAgreement(
        DateTime from,
        CancellationToken cancellationToken
    )
    {
        var reviewed = Table.Where(c =>
            c.Source == ClassificationSource.Officer
            && c.BasedOnAiId != null
            && c.CreatedAt >= from
        );

        var total = await reviewed.CountAsync(cancellationToken);
        var agreed = await reviewed.CountAsync(
            c => c.ThreatLevel == c.BasedOnAi!.ThreatLevel,
            cancellationToken
        );

        return (total, agreed);
    }
}
