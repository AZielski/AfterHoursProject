using Asp.Versioning;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Zaliczenie.ApiService.Auth;
using Zaliczenie.ApiService.Services.Interfaces;
using Zaliczenie.Contracts;

namespace Zaliczenie.ApiService.Controllers;

[ApiController]
[Route("panel/reports")]
[Authorize(Policy = AuthPolicies.Panel)]
[RequireActiveUser]
[ApiVersion("1.0")]
public sealed class PanelReportsController(
    CurrentUserService currentUser,
    IReportService service,
    ILogger<PanelReportsController> logger
) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<List<PanelReportDto>>> GetAll(
        [FromQuery] int? take,
        CancellationToken cancellationToken
    )
    {
        try
        {
            var result = await service.GetPanelReport(
                Math.Clamp(take ?? 100, 1, 500),
                cancellationToken
            );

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
                "Something went wrong during request processing with message {ExceptionMessage}",
                ex.Message
            );
        }

        return Problem();
    }

    [HttpPost("{id:long}/status")]
    public async Task<IActionResult> ChangeStatus(
        long id,
        ChangeReportStatusRequest request,
        CancellationToken cancellationToken
    )
    {
        try
        {
            var result = await service.ChangeStatus(id, request, currentUser, cancellationToken);

            if (result is null)
            {
                return Ok();
            }

            return Conflict(result);
        }
        catch (Exception ex)
        {
            logger.LogError(
                ex,
                "Something went wrong during request processing with message {ExceptionMessage}",
                ex.Message
            );
        }

        return Problem();
    }
}
