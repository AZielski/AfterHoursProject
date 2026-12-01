using System.Net;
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
    [ProducesResponseType(typeof(List<PanelReportDto>), (int)HttpStatusCode.OK)]
    [ProducesResponseType(typeof(string), (int)HttpStatusCode.NotFound)]
    [ProducesResponseType((int)HttpStatusCode.Unauthorized)]
    [ProducesResponseType(typeof(string), (int)HttpStatusCode.InternalServerError)]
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
        return Problem("Unhandled exception occured.");
    }

    [HttpPost("{id:long}/status")]
    [ProducesResponseType(typeof(List<PanelReportDto>), (int)HttpStatusCode.OK)]
    [ProducesResponseType(typeof(string), (int)HttpStatusCode.NotFound)]
    [ProducesResponseType(typeof(string), (int)HttpStatusCode.Conflict)]
    [ProducesResponseType(typeof(string), (int)HttpStatusCode.BadRequest)]
    [ProducesResponseType((int)HttpStatusCode.Unauthorized)]
    [ProducesResponseType(typeof(string), (int)HttpStatusCode.InternalServerError)]
    public async Task<IActionResult> ChangeStatus(
        long id,
        ChangeReportStatusRequest request,
        CancellationToken cancellationToken
    )
    {
        try
        {
            var result = await service.ChangeStatus(id, request, currentUser, cancellationToken);

            return result switch
            {
                Enums.ReportServiceResultStatus.NotFound => NotFound("Report not found."),
                Enums.ReportServiceResultStatus.UknownStatus => BadRequest("Uknown status"),
                Enums.ReportServiceResultStatus.ChangedInMeantime => Conflict(
                    "Status changed while processing request."
                ),
                Enums.ReportServiceResultStatus.CannotTransition => BadRequest(
                    "Cannot transition to given state."
                ),
                Enums.ReportServiceResultStatus.RequiredDescription => BadRequest(
                    "Require description."
                ),
                Enums.ReportServiceResultStatus.OK => throw new NotImplementedException(),
                _ => Problem("Unhandled exception occured."),
            };
        }
        catch (Exception ex)
        {
            logger.LogError(
                ex,
                "Something went wrong during request processing with message {ExceptionMessage}",
                ex.Message
            );
        }
        return Problem("Unhandled exception occured.");
    }
}
