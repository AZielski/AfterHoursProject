using System.Text.Json;
using Zaliczenie.ApiService.Data;
using Zaliczenie.ApiService.Data.Entities;
using Zaliczenie.ApiService.Repositories.Interfaces;

namespace Zaliczenie.ApiService.Repositories;

public class AuditLogRepository(AppDbContext ctx)
    : RepositoryBase<AuditLog>(ctx),
        IAuditLogRepository
{
    public async Task<AuditLog> AddAuditLog(
        long mediaId,
        long reportId,
        Guid staffId,
        CancellationToken cancellationToken
    )
    {
        AuditLog auditLog = new()
        {
            UserId = staffId,
            Action = "view_media",
            EntityType = "media_file",
            EntityId = mediaId.ToString(),
            Details = JsonSerializer.Serialize(new { reportId }),
        };

        await Add(auditLog, cancellationToken);

        return auditLog;
    }

    public async Task AddAuditLog(AuditLog auditLog, CancellationToken cancellationToken)
    {
        await Add(auditLog, cancellationToken);
    }
}
