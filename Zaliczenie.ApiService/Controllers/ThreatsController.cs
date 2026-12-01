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
[Route("panel")]
[Authorize(Policy = AuthPolicies.Panel)]
[RequireActiveUser]
[ApiVersion("1.0")]
public sealed class ThreatsController(
    [FromServices] IThreatService service,
    [FromServices] ILogger<ThreatsController> logger
) : ControllerBase
{
    private const string LogErrorMessage =
        "Cannot process request: {Request} exception: {ExceptionMessage}";
    private const string UnhandledException = "Unhandled exception occurred.";

    // An empty list is a normal answer (no classifications yet), not 404:
    // the panel treats any non-success status as an error.
    [HttpGet("reports/{id:long}/classifications")]
    [ProducesResponseType(typeof(List<ClassificationDto>), (int)HttpStatusCode.OK)]
    [ProducesResponseType((int)HttpStatusCode.Unauthorized)]
    [ProducesResponseType((int)HttpStatusCode.Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), (int)HttpStatusCode.InternalServerError)]
    public async Task<ActionResult<List<ClassificationDto>>> GetClassifications(
        long id,
        CancellationToken cancellationToken
    )
    {
        try
        {
            return Ok(await service.GetClassifications(id, cancellationToken));
        }
        catch (Exception ex)
        {
            logger.LogError(ex, LogErrorMessage, nameof(GetClassifications), ex.Message);
            return Problem(UnhandledException);
        }
    }

    [Authorize(AuthPolicies.Officer)]
    [HttpPost("reports/{id:long}/classifications")]
    [ProducesResponseType(typeof(ClassificationDto), (int)HttpStatusCode.OK)]
    [ProducesResponseType(typeof(ProblemDetails), (int)HttpStatusCode.NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), (int)HttpStatusCode.BadRequest)]
    [ProducesResponseType((int)HttpStatusCode.Unauthorized)]
    [ProducesResponseType((int)HttpStatusCode.Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), (int)HttpStatusCode.InternalServerError)]
    public async Task<ActionResult<ClassificationDto>> SetClassification(
        long id,
        [FromBody] ClassifyReportRequest request,
        CancellationToken cancellationToken
    )
    {
        try
        {
            var (outcome, result, error) = await service.SetClassification(
                id,
                request,
                cancellationToken
            );

            return outcome == ThreatOutcome.Ok ? Ok(result) : ToProblem(outcome, error);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, LogErrorMessage, nameof(SetClassification), ex.Message);
            return Problem(UnhandledException);
        }
    }

    // No alerts is the normal state: 200 with an empty list.
    [HttpGet("alerts")]
    [ProducesResponseType(typeof(List<AlertDto>), (int)HttpStatusCode.OK)]
    [ProducesResponseType((int)HttpStatusCode.Unauthorized)]
    [ProducesResponseType((int)HttpStatusCode.Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), (int)HttpStatusCode.InternalServerError)]
    public async Task<ActionResult<List<AlertDto>>> GetAlerts(
        [FromQuery] bool? openOnly,
        CancellationToken cancellationToken
    )
    {
        try
        {
            return Ok(await service.GetAlerts(openOnly, cancellationToken));
        }
        catch (Exception ex)
        {
            logger.LogError(ex, LogErrorMessage, nameof(GetAlerts), ex.Message);
            return Problem(UnhandledException);
        }
    }

    [HttpPost("alerts/{id:long}/acknowledge")]
    [ProducesResponseType((int)HttpStatusCode.NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), (int)HttpStatusCode.NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), (int)HttpStatusCode.Conflict)]
    [ProducesResponseType((int)HttpStatusCode.Unauthorized)]
    [ProducesResponseType((int)HttpStatusCode.Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), (int)HttpStatusCode.InternalServerError)]
    public async Task<IActionResult> AcknowledgeAlert(long id, CancellationToken cancellationToken)
    {
        try
        {
            var (outcome, error) = await service.AcknowledgeAlert(id, cancellationToken);

            return outcome == ThreatOutcome.Ok ? NoContent() : ToProblem(outcome, error);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, LogErrorMessage, nameof(AcknowledgeAlert), ex.Message);
            return Problem(UnhandledException);
        }
    }

    [Authorize(AuthPolicies.Officer)]
    [HttpPost("alerts/{id:long}/resolve")]
    [ProducesResponseType((int)HttpStatusCode.NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), (int)HttpStatusCode.NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), (int)HttpStatusCode.Conflict)]
    [ProducesResponseType((int)HttpStatusCode.Unauthorized)]
    [ProducesResponseType((int)HttpStatusCode.Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), (int)HttpStatusCode.InternalServerError)]
    public async Task<IActionResult> ResolveAlert(
        long id,
        [FromBody] ResolveAlertRequest request,
        CancellationToken cancellationToken
    )
    {
        try
        {
            var (outcome, error) = await service.Resolve(id, request, cancellationToken);

            return outcome == ThreatOutcome.Ok ? NoContent() : ToProblem(outcome, error);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, LogErrorMessage, nameof(ResolveAlert), ex.Message);
            return Problem(UnhandledException);
        }
    }

    // Every branch returns ProblemDetails ([ApiController] turns a bare NotFound() into one too).
    private ActionResult ToProblem(ThreatOutcome outcome, string? error) =>
        outcome switch
        {
            ThreatOutcome.NotFound => NotFound(),
            ThreatOutcome.Conflict => Problem(
                title: "Operacja odrzucona",
                detail: error,
                statusCode: StatusCodes.Status409Conflict
            ),
            _ => Problem(
                title: "Operacja odrzucona",
                detail: error,
                statusCode: StatusCodes.Status400BadRequest
            ),
        };
}
