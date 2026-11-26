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
public sealed class PanelDasboardController(
    IDashboardService service,
    ILogger<PanelReportsController> logger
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
                "Something went wrong during request processing with message {exceptionMessage}",
                ex.Message
            );
        }

        return Problem();
    }
}
