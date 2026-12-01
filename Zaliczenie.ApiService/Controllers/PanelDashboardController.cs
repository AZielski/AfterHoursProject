using System.Net;
using Asp.Versioning;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Zaliczenie.ApiService.Auth;
using Zaliczenie.ApiService.Services.Interfaces;
using Zaliczenie.Contracts;

namespace Zaliczenie.ApiService.Controllers;

[ApiController]
[Route("panel/dashboard")]
[Authorize(Policy = AuthPolicies.Panel)]
[RequireActiveUser]
[ApiVersion("1.0")]
public sealed class PanelDashboardController(
    IDashboardService service,
    ILogger<PanelDashboardController> logger
) : ControllerBase
{
    [HttpGet]
    [ProducesResponseType(typeof(DashboardStatsDto), (int)HttpStatusCode.OK)]
    [ProducesResponseType((int)HttpStatusCode.Unauthorized)]
    [ProducesResponseType((int)HttpStatusCode.Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), (int)HttpStatusCode.InternalServerError)]
    public async Task<ActionResult<DashboardStatsDto>> GetAll(
        CancellationToken cancellationToken,
        [FromQuery] int hours = 24
    )
    {
        try
        {
            return Ok(await service.GetStats(hours, cancellationToken));
        }
        catch (Exception ex)
        {
            logger.LogError(
                ex,
                "Nie udało się policzyć statystyk dashboardu {ExceptionMessage}",
                ex.Message
            );
        }
        return Problem("Unhandled exception occurred.");
    }
}
