using Microsoft.EntityFrameworkCore;
using Zaliczenie.ApiService.Data;
using Zaliczenie.ApiService.Data.Entities;
using Zaliczenie.ApiService.Enums;
using Zaliczenie.ApiService.Repositories.Interfaces;
using Zaliczenie.Contracts;

namespace Zaliczenie.ApiService.Repositories;

public class TrackedObjectRepository(AppDbContext ctx)
    : RepositoryBase<TrackedObject>(ctx),
        ITrackedObjectsRepository
{
    public async Task<int> GetActiveCount(CancellationToken cancellationToken)
    {
        return await Table.CountAsync(t => t.Status != TrackedObjectStatus.Lost, cancellationToken);
    }

    public async Task<TrackedObject> GetById(long trackId, CancellationToken cancellationToken)
    {
        return await Table.Where(x => x.Id == trackId).SingleAsync(cancellationToken);
    }

    public async Task<List<TrackDto>> GetRecentlySeen(
        DateTime since,
        CancellationToken cancellationToken
    )
    {
        // TrackQueries projects the points and stations in SQL (navigation properties
        // are not loaded on plain entities) and skips tracks that have no points yet.
        return await TrackQueries.LoadAsync(
            Table.Where(t => t.LastSeenAt >= since).OrderByDescending(t => t.LastSeenAt).Take(50),
            cancellationToken
        );
    }
}
