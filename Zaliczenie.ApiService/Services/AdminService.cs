using System.Text.Json;
using Microsoft.Extensions.Logging;
using Zaliczenie.ApiService.Admin;
using Zaliczenie.ApiService.Auth;
using Zaliczenie.ApiService.Data.Entities;
using Zaliczenie.ApiService.Enums;
using Zaliczenie.ApiService.Repositories.Interfaces;
using Zaliczenie.ApiService.Services.Interfaces;
using Zaliczenie.Contracts;

namespace Zaliczenie.ApiService.Services;

public class AdminService(
    IUserRepository repository,
    KeycloakAdminClient keycloakAdmin,
    CurrentUserService currentUserService,
    IAuditLogRepository auditLogRepository,
    ILogger<AdminService> logger
) : IAdminService
{
    private const string NoPesel = "—";

    public async Task<List<AdminUserDto>> GetUsersList(
        string? search,
        string? role,
        CancellationToken cancellationToken
    )
    {
        var users = await repository.GetUsers(search, cancellationToken);

        var members = new Dictionary<string, HashSet<string>>();

        foreach (var r in AppRoles.Manageable)
        {
            members[r] = await keycloakAdmin.GetUserIdsInRoleAsync(r, cancellationToken);
        }

        return
        [
            .. users
                .Select(user => new AdminUserDto(
                    user.Id,
                    user.ExternalSubject,
                    user.DisplayName ?? user.Email ?? user.ExternalSubject,
                    user.Email,
                    NoPesel,
                    user.IsActive,
                    user.CreatedAt,
                    user.LastLoginAt,
                    [.. AppRoles.Manageable.Where(r => members[r].Contains(user.ExternalSubject))]
                ))
                .Where(u => role is null || u.Roles.Contains(role)),
        ];
    }

    public async Task<AdminServiceResultStatus> TrySetUserActive(
        Guid id,
        SetActiveRequest activeRequest,
        CancellationToken cancellationToken
    )
    {
        var user = await repository.GetById(id, cancellationToken);

        if (user is null)
        {
            return AdminServiceResultStatus.NotFound;
        }

        var me = await currentUserService.GetOrCreateAsync(cancellationToken);

        if (user.Id == me.Id && !activeRequest.IsActive)
        {
            return AdminServiceResultStatus.Conflict;
        }

        // Keycloak is the source of truth for sign-in, so update it first; only persist the
        // local flag once it succeeds, and surface an upstream failure instead of a bare 500.
        try
        {
            await keycloakAdmin.SetEnabledAsync(
                user.ExternalSubject,
                activeRequest.IsActive,
                cancellationToken
            );
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogError(
                ex,
                "Keycloak odrzucił zmianę aktywności użytkownika {UserId}",
                user.Id
            );
            return AdminServiceResultStatus.UpstreamError;
        }

        user.IsActive = activeRequest.IsActive;

        await auditLogRepository.AddAuditLog(
            new AuditLog
            {
                UserId = me.Id,
                Action = activeRequest.IsActive ? "unblock_user" : "block_user",
                EntityType = "user",
                EntityId = user.Id.ToString(),
                Details = JsonSerializer.Serialize(new { activeRequest.Reason }),
            },
            cancellationToken
        );

        return AdminServiceResultStatus.Ok;
    }

    public async Task<AdminServiceResultStatus> TrySetUserRole(
        Guid id,
        SetRolesRequest rolesRequest,
        CancellationToken cancellationToken
    )
    {
        var wanted = rolesRequest.Roles.Distinct().ToArray();

        if (wanted.Any(r => !AppRoles.Manageable.Contains(r)))
        {
            return AdminServiceResultStatus.BadRequest;
        }

        var user = await repository.GetById(id, cancellationToken);

        if (user is null)
        {
            return AdminServiceResultStatus.NotFound;
        }

        var me = await currentUserService.GetOrCreateAsync(cancellationToken);

        if (user.Id == me.Id && !wanted.Contains(AppRoles.Admin))
        {
            return AdminServiceResultStatus.Conflict;
        }

        string[] toAdd;
        string[] toRemove;

        try
        {
            var current = (
                await keycloakAdmin.GetUserRolesAsync(user.ExternalSubject, cancellationToken)
            )
                .Where(AppRoles.Manageable.Contains)
                .ToArray();

            toAdd = wanted.Except(current).ToArray();
            toRemove = current.Except(wanted).ToArray();

            await keycloakAdmin.AddRolesAsync(user.ExternalSubject, toAdd, cancellationToken);
            await keycloakAdmin.RemoveRolesAsync(user.ExternalSubject, toRemove, cancellationToken);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogError(ex, "Keycloak odrzucił zmianę ról użytkownika {UserId}", user.Id);
            return AdminServiceResultStatus.UpstreamError;
        }

        await auditLogRepository.AddAuditLog(
            new AuditLog
            {
                UserId = me.Id,
                Action = "set_user_roles",
                EntityType = "user",
                EntityId = user.Id.ToString(),
                Details = JsonSerializer.Serialize(new { added = toAdd, removed = toRemove }),
            },
            cancellationToken
        );

        return AdminServiceResultStatus.Ok;
    }
}
