using Microsoft.EntityFrameworkCore;
using Zaliczenie.ApiService.Data;
using Zaliczenie.ApiService.Data.Entities;
using Zaliczenie.ApiService.Repositories.Interfaces;

namespace Zaliczenie.ApiService.Repositories;

public class TrackPointRepository(AppDbContext ctx)
    : RepositoryBase<TrackPoint>(ctx),
        ITrackPointRepository
{
    public async Task<int> CountTrackPointsForId(long id, CancellationToken cancellationToken)
    {
        return await Table.CountAsync(p => p.TrackedObjectId == id, cancellationToken);
    }
}
