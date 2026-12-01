using Microsoft.EntityFrameworkCore;
using Zaliczenie.ApiService.Data;
using Zaliczenie.ApiService.Data.Entities;
using Zaliczenie.ApiService.Dto;
using Zaliczenie.ApiService.Enums;
using Zaliczenie.ApiService.Repositories.Interfaces;
using Zaliczenie.Contracts;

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
            c.Source == ClassificationSource.Officer && c.BasedOnAiId != null && c.CreatedAt >= from
        );

        var total = await reviewed.CountAsync(cancellationToken);
        var agreed = await reviewed.CountAsync(
            c => c.ThreatLevel == c.BasedOnAi!.ThreatLevel,
            cancellationToken
        );

        return (total, agreed);
    }

    /// <summary>
    /// AI suggestions waiting for an officer (<paramref name="reviewed"/> = false)
    /// or already reviewed ones, each with its latest officer review.
    /// </summary>
    public async Task<List<ClassificationQueueRow>> GetQueue(
        bool reviewed,
        string? source,
        int take,
        CancellationToken cancellationToken
    )
    {
        var all = Table.AsNoTracking();
        var query = all.Where(c => c.Source == ClassificationSource.Ai);

        if (source == "report")
        {
            query = query.Where(c => c.ReportId != null);
        }
        else if (source == "track")
        {
            query = query.Where(c => c.TrackedObjectId != null);
        }

        query = reviewed
            ? query
                .Where(c =>
                    all.Any(o => o.BasedOnAiId == c.Id && o.Source == ClassificationSource.Officer)
                )
                .OrderByDescending(c =>
                    all.Where(o =>
                            o.BasedOnAiId == c.Id && o.Source == ClassificationSource.Officer
                        )
                        .Max(o => (DateTime?)o.CreatedAt)
                )
            : query
                .Where(c =>
                    !all.Any(o => o.BasedOnAiId == c.Id && o.Source == ClassificationSource.Officer)
                )
                .OrderByDescending(c => c.ThreatLevel)
                .ThenBy(c => c.CreatedAt);

        var rows = await query
            .Take(take)
            .Select(c => new
            {
                c.Id,
                c.ReportId,
                c.TrackedObjectId,
                c.ThreatLevel,
                c.Confidence,
                c.Justification,
                c.CreatedAt,
                Description = c.Report != null ? c.Report.Description : null,
                ThumbnailId = c.Report != null
                    ? c
                        .Report.MediaFiles.Where(m => m.MediaType == MediaKind.Photo)
                        .OrderBy(m => m.Id)
                        .Select(m => (long?)m.Id)
                        .FirstOrDefault()
                    : null,
                Review = all.Where(o =>
                        o.BasedOnAiId == c.Id && o.Source == ClassificationSource.Officer
                    )
                    .OrderByDescending(o => o.CreatedAt)
                    .Select(o => new
                    {
                        o.ThreatLevel,
                        o.Justification,
                        OfficerName = o.Officer != null ? o.Officer.DisplayName : null,
                        o.CreatedAt,
                    })
                    .FirstOrDefault(),
            })
            .ToListAsync(cancellationToken);

        return rows.Select(r => new ClassificationQueueRow(
                r.Id,
                r.ReportId,
                r.TrackedObjectId,
                r.ThreatLevel,
                r.Confidence,
                r.Justification,
                r.Description,
                r.ThumbnailId,
                r.CreatedAt,
                r.Review?.ThreatLevel,
                r.Review?.Justification,
                r.Review?.OfficerName,
                r.Review?.CreatedAt
            ))
            .ToList();
    }

    public async Task<Classification?> GetAiById(long id, CancellationToken cancellationToken)
    {
        return await Table
            .AsNoTracking()
            .SingleOrDefaultAsync(
                c => c.Id == id && c.Source == ClassificationSource.Ai,
                cancellationToken
            );
    }

    /// <summary>
    /// Saves the officer review only if the AI suggestion has not been reviewed yet.
    /// The AI row is locked (FOR UPDATE), so of two concurrent reviews only one is saved.
    /// </summary>
    public async Task<bool> TryAddOfficerReview(
        Classification review,
        CancellationToken cancellationToken
    )
    {
        var aiId =
            review.BasedOnAiId
            ?? throw new ArgumentException("Review must point to an AI classification.");

        // Npgsql (Aspire) uses a retrying execution strategy, so a manual transaction
        // has to run inside it as one retriable unit.
        var strategy = Context.Database.CreateExecutionStrategy();

        return await strategy.ExecuteAsync(async () =>
        {
            await using var transaction = await Context.Database.BeginTransactionAsync(
                cancellationToken
            );

            await Context.Database.ExecuteSqlAsync(
                $"SELECT 1 FROM classifications WHERE id = {aiId} FOR UPDATE",
                cancellationToken
            );

            var alreadyReviewed = await Table.AnyAsync(
                o => o.BasedOnAiId == aiId && o.Source == ClassificationSource.Officer,
                cancellationToken
            );

            if (alreadyReviewed)
            {
                return false;
            }

            await Add(review, cancellationToken);
            await transaction.CommitAsync(cancellationToken);

            return true;
        });
    }

    public async Task<List<ClassificationDto>> TrackClassifications(
        long trackId,
        CancellationToken cancellationToken
    )
    {
        return await Table
            .Where(c => c.TrackedObjectId == trackId)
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
            ))
            .ToListAsync(cancellationToken);
    }

    public async Task<bool> AnyAsync(long? reportId, long aiId, CancellationToken cancellationToken)
    {
        return await Table.AnyAsync(
            c => c.Id == aiId && c.ReportId == reportId && c.Source == ClassificationSource.Ai,
            cancellationToken
        );
    }

    public async Task<List<ClassificationDto>> ReportClassifications(
        long reportId,
        CancellationToken cancellationToken
    )
    {
        return await Table
            .Where(c => c.ReportId == reportId)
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
            ))
            .ToListAsync(cancellationToken);
    }
}
