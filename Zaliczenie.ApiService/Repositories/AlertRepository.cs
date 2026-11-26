using Microsoft.EntityFrameworkCore;
using Zaliczenie.ApiService.Data;
using Zaliczenie.ApiService.Data.Entities;
using Zaliczenie.ApiService.Repositories.Interfaces;

namespace Zaliczenie.ApiService.Repositories;

public class AlertRepository(AppDbContext ctx) : RepositoryBase<Alert>(ctx), IAlertRepository
{
    public async Task<int> GetOngoingCount(CancellationToken cancellationToken)
    {
        return await Table.CountAsync(a => a.ResolvedAt == null, cancellationToken);
    }

    public async Task<int> GetUnpickedCount(CancellationToken cancellationToken)
    {
        return await Table.CountAsync(
            a => a.ResolvedAt == null && a.AcknowledgedAt == null,
            cancellationToken
        );
    }
}
