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
            logger.LogError(
                ex,
                "Something went wrong during request processing with message {ExceptionMessage}",
                ex.Message
            );
        }

        return Problem();
    }

    [HttpPost("{id:long}/review")]
    public async Task<IActionResult> Review(
        long id,
        OfficerReviewRequest request,
        CancellationToken cancellationToken
    )
    {
        try
        {
            var (outcome, error) = await service.Review(
                id,
                request,
                currentUser,
                cancellationToken
            );

            return outcome switch
            {
                ReviewOutcome.Reviewed => NoContent(),
                ReviewOutcome.NotFound => NotFound(),
                ReviewOutcome.Invalid => ValidationProblem(
                    new ValidationProblemDetails(
                        new Dictionary<string, string[]> { ["level"] = [error!] }
                    )
                ),
                ReviewOutcome.AlreadyReviewed => Problem(
                    detail: error,
                    statusCode: StatusCodes.Status409Conflict
                ),
                _ => Problem(),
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

        return Problem();
    }
}
