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
    private const string UnhandledException = "Unhandled exception occurred.";
    private const string ExceptionMessage =
        "Something went wrong during request processing with message {ExceptionMessage}";

    [HttpGet]
    [ProducesResponseType(typeof(List<PanelReportDto>), (int)HttpStatusCode.OK)]
    [ProducesResponseType((int)HttpStatusCode.Unauthorized)]
    [ProducesResponseType((int)HttpStatusCode.Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), (int)HttpStatusCode.InternalServerError)]
    public async Task<ActionResult<List<PanelReportDto>>> GetAll(
        [FromQuery] int? take,
        CancellationToken cancellationToken
    )
    {
        try
        {
            return Ok(
                await service.GetPanelReport(Math.Clamp(take ?? 100, 1, 500), cancellationToken)
            );
        }
        catch (Exception ex)
        {
            logger.LogError(ex, ExceptionMessage, ex.Message);
        }
        return Problem(UnhandledException);
    }

    [HttpPost("{id:long}/status")]
    [ProducesResponseType((int)HttpStatusCode.OK)]
    [ProducesResponseType(typeof(string), (int)HttpStatusCode.NotFound)]
    [ProducesResponseType(typeof(string), (int)HttpStatusCode.Conflict)]
    [ProducesResponseType(typeof(string), (int)HttpStatusCode.BadRequest)]
    [ProducesResponseType((int)HttpStatusCode.Unauthorized)]
    [ProducesResponseType((int)HttpStatusCode.Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), (int)HttpStatusCode.InternalServerError)]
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
                ReportServiceResultStatus.OK => Ok(),
                ReportServiceResultStatus.NotFound => NotFound("Report not found."),
                ReportServiceResultStatus.UknownStatus => BadRequest("Unknown status."),
                ReportServiceResultStatus.ChangedInMeantime => Conflict(
                    "Status changed while processing request."
                ),
                ReportServiceResultStatus.CannotTransition => BadRequest(
                    "Cannot transition to given state."
                ),
                ReportServiceResultStatus.RequiredDescription => BadRequest(
                    "This decision requires a comment."
                ),
                _ => Problem(UnhandledException),
            };
        }
        catch (Exception ex)
        {
            logger.LogError(ex, ExceptionMessage, ex.Message);
        }
        return Problem(UnhandledException);
    }
}
