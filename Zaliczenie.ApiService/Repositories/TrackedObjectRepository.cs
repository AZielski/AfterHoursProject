using Microsoft.EntityFrameworkCore;
using Zaliczenie.ApiService.Data;
using Zaliczenie.ApiService.Data.Entities;
using Zaliczenie.ApiService.Enums;
using Zaliczenie.ApiService.Repositories.Interfaces;

namespace Zaliczenie.ApiService.Repositories;

public class TrackedObjectRepository(AppDbContext ctx)
    : RepositoryBase<TrackedObject>(ctx),
        ITrackedObjectsRepository
{
    public async Task<int> GetActiveCount(CancellationToken cancellationToken)
    {
        return await Table.CountAsync(t => t.Status != TrackedObjectStatus.Lost, cancellationToken);
    }
}
