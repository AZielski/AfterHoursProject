using Zaliczenie.ApiService.Enums;
using Zaliczenie.Contracts;

namespace Zaliczenie.ApiService.Services.Interfaces;

public interface IAdminService
{
    Task<List<AdminUserDto>> GetUsersList(
        string? search,
        string? role,
        CancellationToken cancellationToken
    );
    Task<AdminServiceResultStatus> TrySetUserActive(
        Guid id,
        SetActiveRequest activeRequest,
        CancellationToken cancellationToken
    );
    Task<AdminServiceResultStatus> TrySetUserRole(
        Guid id,
        SetRolesRequest rolesRequest,
        CancellationToken cancellationToken
    );
}
