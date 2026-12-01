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
    private const string UnhandledException = "Unhandled exception occurred.";
    private const string LogErrorMessage =
        "Nie udało się policzyć {Part} dashboardu {ExceptionMessage}";

    // Operational counters: always current, never cached.
    [HttpGet]
    [ProducesResponseType(typeof(DashboardLiveDto), (int)HttpStatusCode.OK)]
    [ProducesResponseType((int)HttpStatusCode.Unauthorized)]
    [ProducesResponseType((int)HttpStatusCode.Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), (int)HttpStatusCode.InternalServerError)]
    public async Task<ActionResult<DashboardLiveDto>> GetLive(CancellationToken cancellationToken)
    {
        try
        {
            return Ok(await service.GetLive(cancellationToken));
        }
        catch (Exception ex)
        {
            logger.LogError(ex, LogErrorMessage, "liczników", ex.Message);
        }

        return Problem(UnhandledException);
    }

    // Analytics over a time window: cached in Redis, may lag up to DashboardService.TrendsCacheDuration.
    // Caching sits in the service (not output caching) so authorization and the active-user
    // check still run on every request.
    [HttpGet("trends")]
    [ProducesResponseType(typeof(DashboardTrendsDto), (int)HttpStatusCode.OK)]
    [ProducesResponseType((int)HttpStatusCode.Unauthorized)]
    [ProducesResponseType((int)HttpStatusCode.Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), (int)HttpStatusCode.InternalServerError)]
    public async Task<ActionResult<DashboardTrendsDto>> GetTrends(
        CancellationToken cancellationToken,
        [FromQuery] int hours = 24
    )
    {
        try
        {
            return Ok(await service.GetTrends(hours, cancellationToken));
        }
        catch (Exception ex)
        {
            logger.LogError(ex, LogErrorMessage, "trendów", ex.Message);
        }

        return Problem(UnhandledException);
    }
}
