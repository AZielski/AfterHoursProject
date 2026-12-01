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

    public async Task<List<TrackedObject>> GetRecentlySeen(
        DateTime since,
        CancellationToken cancellationToken
    )
    {
        // ToTrackDto() reads the points and their station, and needs at least one point
        // (it takes the last one), so load the navigations and skip tracks with no points.
        return await Table
            .Where(t => t.LastSeenAt >= since && t.TrackPoints.Count != 0)
            .Include(t => t.TrackPoints)
                .ThenInclude(p => p.Detection!.Device.BaseStation)
            .OrderByDescending(t => t.LastSeenAt)
            .Take(50)
            .ToListAsync(cancellationToken);
    }

    public async Task<IEnumerable<TrackedObject>> GetActiveWithinTreshold(
        DateTime treshold,
        CancellationToken cancellationToken
    )
    {
        return await Table
            .Where(t => t.Status == TrackedObjectStatus.Active && t.LastSeenAt < treshold)
            .ToListAsync(cancellationToken);
    }

    public async Task<List<TrackedObject>> GetActiveSeenSince(
        DateTime since,
        CancellationToken cancellationToken
    )
    {
        // Association looks at each candidate's most recent point, so load the points.
        return await Table
            .Where(t => t.Status == TrackedObjectStatus.Active && t.LastSeenAt >= since)
            .Include(t => t.TrackPoints)
            .ToListAsync(cancellationToken);
    }
}
