using System.Net;
using Asp.Versioning;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Zaliczenie.ApiService.Auth;
using Zaliczenie.ApiService.Enums;
using Zaliczenie.ApiService.Services.Interfaces;
using Zaliczenie.Contracts;

namespace Zaliczenie.ApiService.Controllers;

[ApiController]
[ApiVersion("1.0")]
public sealed class IotController(IIotService service, ILogger<IotController> logger)
    : ControllerBase
{
    private const string ExceptionMessage =
        "Could not process request {RequestName} exception: {ExceptionMessage}";
    private const string UnhandledException = "Unhandled exception occurred.";

    [AllowAnonymous]
    [EnableRateLimiting(RateLimitPolicies.IotIngest)]
    [HttpPost("/iot/messages")]
    [ProducesResponseType((int)HttpStatusCode.NoContent)]
    [ProducesResponseType((int)HttpStatusCode.TooManyRequests)]
    [ProducesResponseType(typeof(string), (int)HttpStatusCode.BadRequest)]
    [ProducesResponseType(typeof(string), (int)HttpStatusCode.Conflict)]
    [ProducesResponseType(typeof(ProblemDetails), (int)HttpStatusCode.InternalServerError)]
    public async Task<IActionResult> Receive(
        [FromBody] EncryptedEnvelope data,
        CancellationToken cancellationToken
    )
    {
        try
        {
            var status = await service.TryReceive(data, cancellationToken);

            return status switch
            {
                IotServiceResultStatus.Ok => NoContent(),
                // Returned for a station code that differs from the sender and for an
                // unregistered device, so the message covers both.
                IotServiceResultStatus.BadRequest => BadRequest(
                    "Unknown sender: the station code does not match or the device is not registered."
                ),
                IotServiceResultStatus.Conflict => Conflict("Repeated message."),
                IotServiceResultStatus.NotCorrectFormat => BadRequest(
                    "Incorrect format of message."
                ),
                IotServiceResultStatus.CannotDecipher => BadRequest("Cannot decipher message."),
                IotServiceResultStatus.UknownMessageType => BadRequest("Unknown message type."),
                IotServiceResultStatus.BadTime => BadRequest(
                    "Message timestamp is outside the allowed window (±2 min)."
                ),
                _ => Problem(UnhandledException),
            };
        }
        catch (Exception ex)
        {
            logger.LogError(ex, ExceptionMessage, nameof(Receive), ex.Message);
            return Problem(UnhandledException);
        }
    }

    // An unknown device has no reports: 200 with an empty list.
    [HttpGet("/panel/iot/devices/{id:int}/health")]
    [Authorize(AuthPolicies.Panel)]
    [ProducesResponseType(typeof(List<DeviceHealthDto>), (int)HttpStatusCode.OK)]
    [ProducesResponseType((int)HttpStatusCode.Unauthorized)]
    [ProducesResponseType((int)HttpStatusCode.Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), (int)HttpStatusCode.InternalServerError)]
    public async Task<IActionResult> ShowHealth(
        [FromQuery] int? take,
        int id,
        CancellationToken cancellationToken
    )
    {
        try
        {
            return Ok(await service.GetHealth(id, take, cancellationToken));
        }
        catch (Exception ex)
        {
            logger.LogError(ex, ExceptionMessage, nameof(ShowHealth), ex.Message);
            return Problem(UnhandledException);
        }
    }

    [HttpGet("/panel/iot/stations")]
    [Authorize(AuthPolicies.Panel)]
    [ProducesResponseType(typeof(List<StationDto>), (int)HttpStatusCode.OK)]
    [ProducesResponseType((int)HttpStatusCode.Unauthorized)]
    [ProducesResponseType((int)HttpStatusCode.Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), (int)HttpStatusCode.InternalServerError)]
    public async Task<IActionResult> GetStations(CancellationToken cancellationToken)
    {
        try
        {
            return Ok(await service.GetStations(cancellationToken));
        }
        catch (Exception ex)
        {
            logger.LogError(ex, ExceptionMessage, nameof(GetStations), ex.Message);
            return Problem(UnhandledException);
        }
    }

    [HttpGet("/panel/iot/tracks")]
    [Authorize(AuthPolicies.Panel)]
    [ProducesResponseType(typeof(List<TrackDto>), (int)HttpStatusCode.OK)]
    [ProducesResponseType((int)HttpStatusCode.Unauthorized)]
    [ProducesResponseType((int)HttpStatusCode.Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), (int)HttpStatusCode.InternalServerError)]
    public async Task<IActionResult> GetTracks(
        [FromQuery] int? minutes,
        CancellationToken cancellationToken
    )
    {
        try
        {
            return Ok(await service.GetTracks(minutes ?? 30, cancellationToken));
        }
        catch (Exception ex)
        {
            logger.LogError(ex, ExceptionMessage, nameof(GetTracks), ex.Message);
            return Problem(UnhandledException);
        }
    }

    [HttpGet("/panel/iot/tracks/{id:long}/classifications")]
    [Authorize(AuthPolicies.Panel)]
    [ProducesResponseType(typeof(List<ClassificationDto>), (int)HttpStatusCode.OK)]
    [ProducesResponseType((int)HttpStatusCode.Unauthorized)]
    [ProducesResponseType((int)HttpStatusCode.Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), (int)HttpStatusCode.InternalServerError)]
    public async Task<IActionResult> GetTracksClassifications(
        long id,
        CancellationToken cancellationToken
    )
    {
        try
        {
            return Ok(await service.GetTracksClassifications(id, cancellationToken));
        }
        catch (Exception ex)
        {
            logger.LogError(ex, ExceptionMessage, nameof(GetTracksClassifications), ex.Message);
            return Problem(UnhandledException);
        }
    }

    [HttpGet("/panel/iot/devices")]
    [Authorize(AuthPolicies.Panel)]
    [ProducesResponseType(typeof(List<IotDeviceDto>), (int)HttpStatusCode.OK)]
    [ProducesResponseType((int)HttpStatusCode.Unauthorized)]
    [ProducesResponseType((int)HttpStatusCode.Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), (int)HttpStatusCode.InternalServerError)]
    public async Task<IActionResult> GetDevices(CancellationToken cancellationToken)
    {
        try
        {
            return Ok(await service.GetDevices(cancellationToken));
        }
        catch (Exception ex)
        {
            logger.LogError(ex, ExceptionMessage, nameof(GetDevices), ex.Message);
            return Problem(UnhandledException);
        }
    }
}
