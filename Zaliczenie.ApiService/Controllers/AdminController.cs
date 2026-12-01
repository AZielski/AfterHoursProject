using System.Net;
using Asp.Versioning;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Zaliczenie.ApiService.Auth;
using Zaliczenie.ApiService.Enums;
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
    [ProducesResponseType(typeof(List<AdminUserDto>), (int)HttpStatusCode.OK)]
    [ProducesResponseType((int)HttpStatusCode.NotFound, Description = "No users were found")]
    [ProducesResponseType(
        (int)HttpStatusCode.InternalServerError,
        Description = "Something went wrong with processing request."
    )]
    [ProducesResponseType((int)HttpStatusCode.Unauthorized)]
    public async Task<ActionResult<List<AdminUserDto>>> GetUserList(
        [FromQuery] string? search,
        [FromQuery] string? role,
        CancellationToken cancellationToken
    )
    {
        try
        {
            var result = await service.GetUsersList(search, role, cancellationToken);

            if (result is null)
            {
                return NotFound();
            }

            return Ok(result);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Could not process request {ErrorMessage}", ex.Message);
            return Problem();
        }
    }

    [HttpPut("users/{id:guid}/roles")]
    [ProducesResponseType((int)HttpStatusCode.NoContent, Description = "Everything went OK.")]
    [ProducesResponseType((int)HttpStatusCode.NotFound, Description = "User does not exists.")]
    [ProducesResponseType(
        (int)HttpStatusCode.Conflict,
        Description = "You cannot demote yourself."
    )]
    [ProducesResponseType(
        (int)HttpStatusCode.InternalServerError,
        Description = "Unhandled error occured"
    )]
    [ProducesResponseType((int)HttpStatusCode.Unauthorized)]
    public async Task<IActionResult> SetRoles(
        Guid id,
        [FromBody] SetRolesRequest rolesRequest,
        CancellationToken cancellationToken
    )
    {
        try
        {
            var reason = await service.TrySetUserRole(id, rolesRequest, cancellationToken);

            return reason switch
            {
                AdminServiceResultStatus.Conflict => Conflict("You cannot demote yourself."),
                AdminServiceResultStatus.NotFound => NotFound(
                    "User you want to assign role does not exists."
                ),
                AdminServiceResultStatus.Ok => NoContent(),
                _ => Problem("Unhandled error occured"),
            };
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Could not process request {ErrorMessage}", ex.Message);
            return Problem("Unhandled error occured");
        }
    }

    [HttpPut("users/{id:guid}/active")]
    [ProducesResponseType((int)HttpStatusCode.NoContent, Description = "Everything went OK.")]
    [ProducesResponseType((int)HttpStatusCode.NotFound, Description = "User does not exists.")]
    [ProducesResponseType(
        (int)HttpStatusCode.Conflict,
        Description = "You cannot demote yourself."
    )]
    [ProducesResponseType((int)HttpStatusCode.BadRequest, Description = "Role was not recognized.")]
    [ProducesResponseType(
        (int)HttpStatusCode.InternalServerError,
        Description = "Unhandled error occured"
    )]
    [ProducesResponseType((int)HttpStatusCode.Unauthorized)]
    public async Task<IActionResult> SetActive(
        Guid id,
        [FromBody] SetActiveRequest activeRequest,
        CancellationToken cancellationToken
    )
    {
        try
        {
            var reason = await service.TrySetUserActive(id, activeRequest, cancellationToken);

            return reason switch
            {
                AdminServiceResultStatus.Conflict => Conflict(
                    "You cannot remove rights from yourself."
                ),
                AdminServiceResultStatus.NotFound => NotFound("User not found"),
                AdminServiceResultStatus.Ok => NoContent(),
                AdminServiceResultStatus.BadRequest => BadRequest("Role was not recognized."),
                _ => Problem(),
            };
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Could not process request {ErrorMessage}", ex.Message);
            return Problem();
        }
    }
}
