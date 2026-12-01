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
public sealed class PanelDasboardController(
    IDashboardService service,
    ILogger<PanelDasboardController> logger
) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<List<PanelReportDto>>> GetAll(
        CancellationToken cancellationToken,
        [FromQuery] int hours = 24
    )
    {
        try
        {
            var result = await service.GetStats(hours, cancellationToken);

            if (result is null)
            {
                return NotFound("There are no reports.");
            }

            return Ok(result);
        }
        catch (Exception ex)
        {
            logger.LogError(
                ex,
                "Nie udało się policzyć statystyk dashboardu {ExceptionMessage}",
                ex.Message
            );
        }

        return Problem();
    }
}
