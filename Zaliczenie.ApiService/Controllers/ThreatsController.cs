using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Zaliczenie.ApiService.Auth;
using Zaliczenie.ApiService.Services.Interfaces;
using Zaliczenie.Contracts;

namespace Zaliczenie.ApiService.Controllers;

[ApiController]
[Route("panel")]
[Authorize(Policy = AuthPolicies.Panel)]
[RequireActiveUser]
public sealed class ThreatsController(IThreatService service, ILogger<ThreatsController> logger)
    : ControllerBase
{
    [HttpGet("/reports/{id:long}/classifications")]
    public async Task<ActionResult<List<PanelReportDto>>> GetClassifications(
        long id,
        CancellationToken cancellationToken
    )
    {
        try
        {
            var result = await service.GetClassifications(id, cancellationToken);

            if (result is null)
            {
                return NotFound("There are no reports.");
            }

            return Ok(result);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Nie udało się policzyć statystyk dashboardu");
        }

        return Problem();
    }

    [Authorize(AuthPolicies.Officer)]
    [HttpPost("/reports/{id:long}/classifications")]
    public async Task<IActionResult> SetClassification(
        [FromBody] ClassifyReportRequest request,
        long id,
        CancellationToken cancellationToken
    )
    {
        try
        {
            var (result, message) = await service.SetClassification(id, request, cancellationToken);

            if (result is null)
            {
                return Problem("Rejected", message, statusCode: StatusCodes.Status400BadRequest);
            }

            return Ok(result);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Nie udało się policzyć statystyk dashboardu");
        }

        return Problem();
    }

    [HttpGet("/alerts")]
    public async Task<IActionResult> GetAlerts(
        [FromQuery] bool? openOnly,
        CancellationToken cancellationToken
    )
    {
        try
        {
            var result = await service.GetAlerts(openOnly, cancellationToken);

            if (result is null)
            {
                return NotFound("There are no reports.");
            }

            return Ok(result);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Nie udało się policzyć statystyk dashboardu");
        }

        return Problem();
    }

    [HttpPost("/alerts/{id:long}/acknowledge")]
    public async Task<IActionResult> AcknowledgeAlert(long id, CancellationToken cancellationToken)
    {
        try
        {
            var result = await service.AcknowledgeAlert(id, cancellationToken);

            if (result is null)
            {
                return NotFound("There are no reports.");
            }

            return Ok(result);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Nie udało się policzyć statystyk dashboardu");
        }

        return Problem();
    }

    [Authorize(AuthPolicies.Officer)]
    [HttpPost("/alerts/{id:long}/resolve")]
    public async Task<IActionResult> ResolveAlert(
        [FromBody] ResolveAlertRequest request,
        long id,
        CancellationToken cancellationToken
    )
    {
        try
        {
            var result = await service.Resolve(id, request, cancellationToken);

            if (result is null)
            {
                return NotFound("There are no reports.");
            }

            return Ok(result);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Nie udało się policzyć statystyk dashboardu");
        }

        return Problem();
    }
}
