using Zaliczenie.ApiService.Data.Entities;

namespace Zaliczenie.ApiService.Repositories.Interfaces;

public interface IAuditLogRepository
{
    Task<AuditLog> AddAuditLog(
        long mediaId,
        long reportId,
        Guid staffId,
        CancellationToken cancellationToken
    );

    Task AddAuditLog(AuditLog auditLog, CancellationToken cancellationToken);
}
