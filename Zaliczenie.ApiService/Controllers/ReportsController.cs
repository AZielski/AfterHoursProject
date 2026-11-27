using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Zaliczenie.ApiService.Auth;
using Zaliczenie.ApiService.Services.Interfaces;
using Zaliczenie.Contracts;

namespace Zaliczenie.ApiService.Controllers;

[ApiController]
[Route("reports")]
[RequireActiveUser]
public class ReportsController(
    CurrentUserService currentUser,
    IReportService service,
    ILogger<ReportsController> logger
) : Controller
{
    private const long MaxUploadBytes = 40L * 1024 * 1024;

    [HttpPost]
    [Authorize(Policy = AuthPolicies.Resident)]
    [Consumes("multipart/form-data")]
    [RequestSizeLimit(MaxUploadBytes)]
    public async Task<IActionResult> Create(
        [FromForm] string metadata,
        IFormFile file,
        CancellationToken cancellationToken
    )
    {
        try
        {
            (CreateReportResponse? data, string? reason) = await service.TryCreateReport(
                metadata,
                file,
                currentUser,
                cancellationToken
            );

            if (data != null)
            {
                // a retried upload of the same report returns the existing one
                return data.AlreadyExisted
                    ? Ok(data)
                    : CreatedAtAction(nameof(GetDetails), new { id = data.Id }, data);
            }

            return BadRequest(reason);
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

    [HttpGet("mine")]
    [Authorize(Policy = AuthPolicies.Resident)]
    public async Task<ActionResult<List<ReportSummaryDto>>> GetMine(
        CancellationToken cancellationToken
    )
    {
        try
        {
            var result = await service.GetMine(currentUser, cancellationToken);

            if (!result.Any())
            {
                return NotFound("Reports for you were not found. You probebly have none.");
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

    [HttpGet("{id:long}")]
    [Authorize(Policy = AuthPolicies.Resident)]
    public async Task<ActionResult<ReportDetailsDto>> GetDetails(
        long id,
        CancellationToken cancellationToken
    )
    {
        try
        {
            var result = await service.GetDetails(id, currentUser, cancellationToken);

            if (result is null)
            {
                return NotFound("Reports for you were not found. You probebly have none.");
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

    [HttpGet("{id:long}/media/{mediaId:long}")]
    [Authorize]
    public async Task<IActionResult> GetMedia(
        long id,
        long mediaId,
        CancellationToken cancellationToken
    )
    {
        try
        {
            var result = await service.GetMedia(id, mediaId, currentUser, cancellationToken);

            if (result is null)
            {
                return NotFound("Media were not found for given identificator.");
            }

            return File(result.Value.stream, result.Value.mimeType, true);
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
