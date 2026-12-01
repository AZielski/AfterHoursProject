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
[ApiVersion("1.0")]
[Route("panel/classifications")]
[Authorize(Policy = AuthPolicies.Officer)]
[RequireActiveUser]
public sealed class PanelClassificationsController(
    CurrentUserService currentUser,
    IClassificationService service,
    ILogger<PanelClassificationsController> logger
) : ControllerBase
{
    private const string UnhandledException = "Unhandled exception occurred.";
    private const string ExceptionMessage =
        "Something went wrong during request processing with message {ExceptionMessage}";

    // An empty queue is 200 with an empty list.
    [HttpGet]
    [ProducesResponseType(typeof(List<ClassificationQueueItemDto>), (int)HttpStatusCode.OK)]
    [ProducesResponseType((int)HttpStatusCode.Unauthorized)]
    [ProducesResponseType((int)HttpStatusCode.Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), (int)HttpStatusCode.InternalServerError)]
    public async Task<ActionResult<List<ClassificationQueueItemDto>>> GetQueue(
        [FromQuery] string state = "pending",
        [FromQuery] string? source = null,
        CancellationToken cancellationToken = default
    )
    {
        try
        {
            return Ok(await service.GetQueue(state, source, cancellationToken));
        }
        catch (Exception ex)
        {
            logger.LogError(ex, ExceptionMessage, ex.Message);
        }
        return Problem(UnhandledException);
    }

    [HttpPost("{id:long}/review")]
    [ProducesResponseType((int)HttpStatusCode.NoContent)]
    [ProducesResponseType(typeof(string), (int)HttpStatusCode.NotFound)]
    [ProducesResponseType(typeof(string), (int)HttpStatusCode.BadRequest)]
    [ProducesResponseType(typeof(string), (int)HttpStatusCode.Conflict)]
    [ProducesResponseType((int)HttpStatusCode.Unauthorized)]
    [ProducesResponseType((int)HttpStatusCode.Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), (int)HttpStatusCode.InternalServerError)]
    public async Task<IActionResult> Review(
        long id,
        OfficerReviewRequest request,
        CancellationToken cancellationToken
    )
    {
        try
        {
            var outcome = await service.Review(id, request, currentUser, cancellationToken);

            return outcome switch
            {
                ReviewOutcome.Reviewed => NoContent(),
                ReviewOutcome.NotFound => NotFound("Classification not found."),
                ReviewOutcome.Invalid => BadRequest("One or more validation errors occurred."),
                ReviewOutcome.AlreadyReviewed => Conflict("Already reviewed."),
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
