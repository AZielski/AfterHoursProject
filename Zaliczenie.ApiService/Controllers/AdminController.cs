using Asp.Versioning;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Zaliczenie.ApiService.Auth;
using Zaliczenie.ApiService.Services.Interfaces;
using Zaliczenie.Contracts;

namespace Zaliczenie.ApiService.Controllers;

[ApiController]
[Route("admin")]
[Authorize(Policy = AuthPolicies.Admin)]
[RequireActiveUser]
[ApiVersion("1.0")]
public sealed class AdminController(IAdminService service, ILogger<AdminController> logger)
    : ControllerBase
{
    [HttpGet("users")]
    public async Task<ActionResult<List<AdminUserDto>>> GetUserList(
        [FromQuery] string? search,
        [FromQuery] string? role,
        CancellationToken cancellationToken
    )
    {
        try
        {
            return Ok(await service.GetUsersList(search, role, cancellationToken));
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Could not process request {ErrorMessage}", ex.Message);
            return Problem();
        }
    }

    [HttpPut("users/{id:guid}/roles")]
    public async Task<IActionResult> SetRoles(
        Guid id,
        [FromBody] SetRolesRequest rolesRequest,
        CancellationToken cancellationToken
    )
    {
        try
        {
            var (isSuccess, reason) = await service.TrySetUserRole(
                id,
                rolesRequest,
                cancellationToken
            );

            return isSuccess ? NoContent() : BadRequest(reason);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Could not process request {ErrorMessage}", ex.Message);
            return Problem();
        }
    }

    [HttpPut("users/{id:guid}/active")]
    public async Task<IActionResult> SetActive(
        Guid id,
        [FromBody] SetActiveRequest activeRequest,
        CancellationToken cancellationToken
    )
    {
        try
        {
            var (isSuccess, reason) = await service.TrySetUserActive(
                id,
                activeRequest,
                cancellationToken
            );

            return isSuccess ? NoContent() : BadRequest(reason);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Could not process request {ErrorMessage}", ex.Message);
            return Problem();
        }
    }
}
