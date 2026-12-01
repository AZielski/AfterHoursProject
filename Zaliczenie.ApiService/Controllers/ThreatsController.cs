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
public sealed class ThreatsController(IThreatService service) : ControllerBase
{
    // Relative routes: a leading "/" would drop the "panel" prefix.
    [HttpGet("reports/{id:long}/classifications")]
    public async Task<ActionResult<List<ClassificationDto>>> GetClassifications(
        long id,
        CancellationToken cancellationToken
    )
    {
        return Ok(await service.GetClassifications(id, cancellationToken));
    }

    [Authorize(AuthPolicies.Officer)]
    [HttpPost("reports/{id:long}/classifications")]
    public async Task<IActionResult> SetClassification(
        long id,
        [FromBody] ClassifyReportRequest request,
        CancellationToken cancellationToken
    )
    {
        var (outcome, result, error) = await service.SetClassification(
            id,
            request,
            cancellationToken
        );

        return outcome == ThreatOutcome.Ok ? Ok(result) : ToProblem(outcome, error);
    }

    [HttpGet("alerts")]
    public async Task<ActionResult<List<AlertDto>>> GetAlerts(
        [FromQuery] bool? openOnly,
        CancellationToken cancellationToken
    )
    {
        return Ok(await service.GetAlerts(openOnly, cancellationToken));
    }

    [HttpPost("alerts/{id:long}/acknowledge")]
    public async Task<IActionResult> AcknowledgeAlert(long id, CancellationToken cancellationToken)
    {
        var (outcome, error) = await service.AcknowledgeAlert(id, cancellationToken);

        return outcome == ThreatOutcome.Ok ? NoContent() : ToProblem(outcome, error);
    }

    [Authorize(AuthPolicies.Officer)]
    [HttpPost("alerts/{id:long}/resolve")]
    public async Task<IActionResult> ResolveAlert(
        long id,
        [FromBody] ResolveAlertRequest request,
        CancellationToken cancellationToken
    )
    {
        var (outcome, error) = await service.Resolve(id, request, cancellationToken);

        return outcome == ThreatOutcome.Ok ? NoContent() : ToProblem(outcome, error);
    }

    private IActionResult ToProblem(ThreatOutcome outcome, string? error) =>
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
