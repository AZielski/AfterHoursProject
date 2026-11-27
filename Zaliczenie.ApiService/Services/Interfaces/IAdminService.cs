using Zaliczenie.Contracts;

namespace Zaliczenie.ApiService.Services.Interfaces;

public interface IAdminService
{
    Task<List<AdminUserDto>> GetUsersList(
        string? search,
        string? role,
        CancellationToken cancellationToken
    );
    Task<(bool isSuccess, string reason)> TrySetUserActive(
        Guid id,
        SetActiveRequest activeRequest,
        CancellationToken cancellationToken
    );
    Task<(bool isSuccess, string reason)> TrySetUserRole(
        Guid id,
        SetRolesRequest rolesRequest,
        CancellationToken cancellationToken
    );
}
