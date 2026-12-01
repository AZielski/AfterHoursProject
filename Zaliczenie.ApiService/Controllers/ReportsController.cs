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
[Route("reports")]
[RequireActiveUser]
[ApiVersion("1.0")]
public class ReportsController(
    CurrentUserService currentUser,
    IReportService service,
    ILogger<ReportsController> logger
) : ControllerBase
{
    private const long MaxUploadBytes = 40L * 1024 * 1024;
    private const string UnhandledException = "Unhandled exception occurred.";
    private const string ExceptionMessage =
        "Something went wrong during request processing with message {ExceptionMessage}";

    [HttpPost]
    [Authorize(Policy = AuthPolicies.Resident)]
    [Consumes("multipart/form-data")]
    [RequestSizeLimit(MaxUploadBytes)]
    [ProducesResponseType(typeof(CreateReportResponse), (int)HttpStatusCode.Created)]
    [ProducesResponseType(typeof(CreateReportResponse), (int)HttpStatusCode.OK)]
    [ProducesResponseType(typeof(string), (int)HttpStatusCode.BadRequest)]
    [ProducesResponseType((int)HttpStatusCode.Unauthorized)]
    [ProducesResponseType((int)HttpStatusCode.Forbidden)]
    [ProducesResponseType((int)HttpStatusCode.RequestEntityTooLarge)]
    [ProducesResponseType(typeof(ProblemDetails), (int)HttpStatusCode.UnsupportedMediaType)]
    [ProducesResponseType(typeof(ProblemDetails), (int)HttpStatusCode.InternalServerError)]
    public async Task<ActionResult<CreateReportResponse>> Create(
        [FromForm] string metadata,
        IFormFile file,
        CancellationToken cancellationToken
    )
    {
        try
        {
            (CreateReportResponse? data, ReportServiceResultStatus reason) =
                await service.TryCreateReport(metadata, file, currentUser, cancellationToken);

            return reason switch
            {
                // New report: 201 + Location. Repeated submission (same ClientReportId): 200.
                ReportServiceResultStatus.OK when data!.AlreadyExisted => Ok(data),
                ReportServiceResultStatus.OK => CreatedAtAction(
                    nameof(GetDetails),
                    new { id = data.Id },
                    data
                ),
                ReportServiceResultStatus.IncorrectMetadataFormat => BadRequest(
                    "Incorrect metadata format."
                ),
                ReportServiceResultStatus.NoMetadata => BadRequest("No metadata."),
                ReportServiceResultStatus.FileIsEmpty => BadRequest("File is empty."),
                ReportServiceResultStatus.UnhandledFileFormat => Problem(
                    detail: "Unhandled file format.",
                    statusCode: (int)HttpStatusCode.UnsupportedMediaType
                ),
                ReportServiceResultStatus.ControlSumDoesNotMatch => BadRequest(
                    "File does not match its checksum."
                ),
                _ => Problem(UnhandledException),
            };
        }
        catch (Exception ex)
        {
            logger.LogError(ex, ExceptionMessage, ex.Message);
            return Problem(UnhandledException);
        }
    }

    // A resident without reports gets an empty list, not 404 (the mobile app reads the body as a list).
    [HttpGet("mine")]
    [Authorize(Policy = AuthPolicies.Resident)]
    [ProducesResponseType(typeof(List<ReportSummaryDto>), (int)HttpStatusCode.OK)]
    [ProducesResponseType((int)HttpStatusCode.Unauthorized)]
    [ProducesResponseType((int)HttpStatusCode.Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), (int)HttpStatusCode.InternalServerError)]
    public async Task<ActionResult<List<ReportSummaryDto>>> GetMine(
        CancellationToken cancellationToken
    )
    {
        try
        {
            return Ok(await service.GetMine(currentUser, cancellationToken));
        }
        catch (Exception ex)
        {
            logger.LogError(ex, ExceptionMessage, ex.Message);
            return Problem(UnhandledException);
        }
    }

    [HttpGet("{id:long}")]
    [Authorize(Policy = AuthPolicies.Resident)]
    [ProducesResponseType(typeof(ReportDetailsDto), (int)HttpStatusCode.OK)]
    [ProducesResponseType(typeof(string), (int)HttpStatusCode.NotFound)]
    [ProducesResponseType((int)HttpStatusCode.Unauthorized)]
    [ProducesResponseType((int)HttpStatusCode.Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), (int)HttpStatusCode.InternalServerError)]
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
                return NotFound($"Report {id} was not found.");
            }

            return Ok(result);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, ExceptionMessage, ex.Message);
            return Problem(UnhandledException);
        }
    }

    // The body is the raw file (photo or video), so Stream gives a binary schema in OpenAPI.
    [HttpGet("{id:long}/media/{mediaId:long}")]
    [Authorize]
    [ProducesResponseType(
        typeof(Stream),
        (int)HttpStatusCode.OK,
        "image/jpeg",
        "image/png",
        "video/mp4",
        "video/3gpp",
        "video/quicktime"
    )]
    [ProducesResponseType(typeof(string), (int)HttpStatusCode.NotFound)]
    [ProducesResponseType((int)HttpStatusCode.Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), (int)HttpStatusCode.InternalServerError)]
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
                return NotFound("Media were not found for given identifier.");
            }

            return File(result.Value.stream, result.Value.mimeType, true);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, ExceptionMessage, ex.Message);
            return Problem(UnhandledException);
        }
    }
}
