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
    [ProducesResponseType(
        typeof(List<AdminUserDto>),
        (int)HttpStatusCode.OK,
        Description = "Users matching the filters (an empty list when none match)."
    )]
    [ProducesResponseType(
        typeof(ProblemDetails),
        (int)HttpStatusCode.InternalServerError,
        Description = "Something went wrong with processing request (e.g. Keycloak unavailable)."
    )]
    [ProducesResponseType((int)HttpStatusCode.Unauthorized)]
    [ProducesResponseType((int)HttpStatusCode.Forbidden, Description = "Admin role required.")]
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
    [ProducesResponseType((int)HttpStatusCode.NoContent, Description = "Everything went OK.")]
    [ProducesResponseType(
        typeof(string),
        (int)HttpStatusCode.NotFound,
        Description = "User does not exist."
    )]
    [ProducesResponseType(
        typeof(string),
        (int)HttpStatusCode.Conflict,
        Description = "You cannot remove Admin rights from yourself."
    )]
    [ProducesResponseType(
        typeof(string),
        (int)HttpStatusCode.BadRequest,
        Description = "Role was not recognized."
    )]
    [ProducesResponseType(
        typeof(ProblemDetails),
        (int)HttpStatusCode.BadGateway,
        Description = "Identity provider (Keycloak) unavailable."
    )]
    [ProducesResponseType(
        typeof(ProblemDetails),
        (int)HttpStatusCode.InternalServerError,
        Description = "Unhandled error occurred."
    )]
    [ProducesResponseType((int)HttpStatusCode.Unauthorized)]
    [ProducesResponseType((int)HttpStatusCode.Forbidden, Description = "Admin role required.")]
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
                AdminServiceResultStatus.Conflict => Conflict(
                    "You cannot remove Admin rights from yourself."
                ),
                AdminServiceResultStatus.NotFound => NotFound(
                    "User you want to assign roles to does not exist."
                ),
                AdminServiceResultStatus.BadRequest => BadRequest("Role was not recognized."),
                AdminServiceResultStatus.UpstreamError => Problem(
                    "Identity provider (Keycloak) could not process the request.",
                    statusCode: StatusCodes.Status502BadGateway
                ),
                AdminServiceResultStatus.Ok => NoContent(),
                _ => Problem("Unhandled error occurred."),
            };
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Could not process request {ErrorMessage}", ex.Message);
            return Problem("Unhandled error occurred.");
        }
    }

    [HttpPut("users/{id:guid}/active")]
    [ProducesResponseType((int)HttpStatusCode.NoContent, Description = "Everything went OK.")]
    [ProducesResponseType(
        typeof(string),
        (int)HttpStatusCode.NotFound,
        Description = "User does not exist."
    )]
    [ProducesResponseType(
        typeof(string),
        (int)HttpStatusCode.Conflict,
        Description = "You cannot block yourself."
    )]
    [ProducesResponseType(
        typeof(ProblemDetails),
        (int)HttpStatusCode.BadGateway,
        Description = "Identity provider (Keycloak) unavailable."
    )]
    [ProducesResponseType(
        typeof(ProblemDetails),
        (int)HttpStatusCode.InternalServerError,
        Description = "Unhandled error occurred."
    )]
    [ProducesResponseType((int)HttpStatusCode.Unauthorized)]
    [ProducesResponseType((int)HttpStatusCode.Forbidden, Description = "Admin role required.")]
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
                AdminServiceResultStatus.Conflict => Conflict("You cannot block yourself."),
                AdminServiceResultStatus.NotFound => NotFound("User not found"),
                AdminServiceResultStatus.UpstreamError => Problem(
                    "Identity provider (Keycloak) could not process the request.",
                    statusCode: StatusCodes.Status502BadGateway
                ),
                AdminServiceResultStatus.Ok => NoContent(),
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
