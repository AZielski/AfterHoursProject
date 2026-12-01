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
    [HttpGet]
    [ProducesResponseType(typeof(List<ClassificationQueueItemDto>), (int)HttpStatusCode.OK)]
    [ProducesResponseType(typeof(string), (int)HttpStatusCode.NotFound)]
    [ProducesResponseType((int)HttpStatusCode.Unauthorized)]
    [ProducesResponseType(typeof(string), (int)HttpStatusCode.InternalServerError)]
    public async Task<ActionResult<List<ClassificationQueueItemDto>>> GetQueue(
        [FromQuery] string state = "pending",
        [FromQuery] string? source = null,
        CancellationToken cancellationToken = default
    )
    {
        try
        {
            var result = await service.GetQueue(state, source, cancellationToken);

            if (result is null)
            {
                return NotFound($"Queue for state: {state} and source: {source} not found.");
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

    [HttpPost("{id:long}/review")]
    [ProducesResponseType((int)HttpStatusCode.NoContent)]
    [ProducesResponseType(typeof(string), (int)HttpStatusCode.NotFound)]
    [ProducesResponseType(typeof(string), (int)HttpStatusCode.BadRequest)]
    [ProducesResponseType(typeof(string), (int)HttpStatusCode.Conflict)]
    [ProducesResponseType((int)HttpStatusCode.Unauthorized)]
    [ProducesResponseType(typeof(string), (int)HttpStatusCode.InternalServerError)]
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
                ReviewOutcome.NotFound => NotFound("Not found"),
                ReviewOutcome.Invalid => BadRequest("One or more validation error occured."),
                ReviewOutcome.AlreadyReviewed => Conflict("Already reviewed."),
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
