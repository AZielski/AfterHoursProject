using System.Net;
using Asp.Versioning;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Zaliczenie.ApiService.Auth;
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

    [AllowAnonymous]
    [HttpPost("/iot/messages")]
    [ProducesResponseType((int)HttpStatusCode.NoContent)]
    [ProducesResponseType(typeof(string), (int)HttpStatusCode.BadRequest)]
    [ProducesResponseType(typeof(string), (int)HttpStatusCode.Conflict)]
    [ProducesResponseType(typeof(string), (int)HttpStatusCode.InternalServerError)]
    public async Task<IActionResult> Receive(
        [FromBody] EncryptedEnvelope data,
        CancellationToken cancellationToken
    )
    {
        try
        {
            var error = await service.TryReceive(data, cancellationToken);

            return error switch
            {
                Enums.IotServiceResultStatus.BadRequest => BadRequest(
                    "Station code does not match."
                ),
                Enums.IotServiceResultStatus.Conflict => Conflict("Repeated message."),
                Enums.IotServiceResultStatus.Ok => NoContent(),
                Enums.IotServiceResultStatus.NotCorrectFormat => BadRequest(
                    "Incorrect format of message."
                ),
                Enums.IotServiceResultStatus.CannotDecipher => BadRequest(
                    "Cannot decipher message."
                ),
                Enums.IotServiceResultStatus.UknownMessageType => BadRequest(
                    "Uknown message type."
                ),
                Enums.IotServiceResultStatus.BadTime => BadRequest(),
                _ => Problem("Unhadled exception occured."),
            };
        }
        catch (Exception ex)
        {
            logger.LogError(ex, ExceptionMessage, nameof(Receive), ex.Message);
            return Problem("Unhadled exception occured.");
        }
    }

    [HttpGet("/panel/iot/devices/{id:int}/health")]
    [Authorize(AuthPolicies.Panel)]
    [ProducesResponseType(typeof(List<DeviceHealthDto>), (int)HttpStatusCode.OK)]
    [ProducesResponseType(typeof(string), (int)HttpStatusCode.NotFound)]
    [ProducesResponseType(typeof(string), (int)HttpStatusCode.InternalServerError)]
    [ProducesResponseType((int)HttpStatusCode.Unauthorized)]
    public async Task<IActionResult> ShowHealth(
        [FromQuery] int? take,
        int id,
        CancellationToken cancellationToken
    )
    {
        try
        {
            var result = await service.GetHealth(id, take, cancellationToken);

            if (result is null)
            {
                return NotFound($"Health params not available for {id}");
            }

            return Ok(result);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, ExceptionMessage, nameof(ShowHealth), ex.Message);
            return Problem("Unhadled exception occured");
        }
    }

    [HttpGet("/panel/iot/stations")]
    [Authorize(AuthPolicies.Panel)]
    [ProducesResponseType(typeof(List<StationDto>), (int)HttpStatusCode.OK)]
    [ProducesResponseType(typeof(string), (int)HttpStatusCode.NotFound)]
    [ProducesResponseType(typeof(string), (int)HttpStatusCode.InternalServerError)]
    [ProducesResponseType((int)HttpStatusCode.Unauthorized)]
    public async Task<IActionResult> GetStations(CancellationToken cancellationToken)
    {
        try
        {
            var result = await service.GetStations(cancellationToken);

            if (result is null)
            {
                return NotFound("Stations not found.");
            }

            return Ok(result);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, ExceptionMessage, nameof(GetStations), ex.Message);
            return Problem("Unhandled exception occured.");
        }
    }

    [HttpGet("/panel/iot/tracks")]
    [Authorize(AuthPolicies.Panel)]
    [ProducesResponseType(typeof(List<TrackDto>), (int)HttpStatusCode.OK)]
    [ProducesResponseType(typeof(string), (int)HttpStatusCode.NotFound)]
    [ProducesResponseType(typeof(string), (int)HttpStatusCode.InternalServerError)]
    [ProducesResponseType((int)HttpStatusCode.Unauthorized)]
    public async Task<IActionResult> GetTracks(
        [FromQuery] int? minutes,
        CancellationToken cancellationToken
    )
    {
        try
        {
            var result = await service.GetTracks(minutes ?? 30, cancellationToken);

            if (result is null)
            {
                return NotFound("Tracks not found.");
            }

            return Ok(result);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, ExceptionMessage, nameof(GetTracks), ex.Message);
            return Problem("Unhandled exception occured.");
        }
    }

    [HttpGet("/panel/iot/tracks/{id:long}/classifications")]
    [Authorize(AuthPolicies.Panel)]
    [ProducesResponseType(typeof(List<ClassificationDto>), (int)HttpStatusCode.OK)]
    [ProducesResponseType(typeof(string), (int)HttpStatusCode.NotFound)]
    [ProducesResponseType(typeof(string), (int)HttpStatusCode.InternalServerError)]
    [ProducesResponseType((int)HttpStatusCode.Unauthorized)]
    public async Task<IActionResult> GetTracksClassifications(
        long id,
        CancellationToken cancellationToken
    )
    {
        try
        {
            var result = await service.GetTracksClassifications(id, cancellationToken);

            if (result is null)
            {
                return NotFound("Tracks classification not found.");
            }

            return Ok(result);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, ExceptionMessage, nameof(GetTracksClassifications), ex.Message);
            return Problem();
        }
    }

    [HttpGet("/panel/iot/devices")]
    [Authorize(AuthPolicies.Panel)]
    [ProducesResponseType(typeof(List<StationDto>), (int)HttpStatusCode.OK)]
    [ProducesResponseType(typeof(string), (int)HttpStatusCode.NotFound)]
    [ProducesResponseType((int)HttpStatusCode.Unauthorized)]
    [ProducesResponseType(typeof(string), (int)HttpStatusCode.InternalServerError)]
    public async Task<IActionResult> GetDevices(CancellationToken cancellationToken)
    {
        try
        {
            var result = await service.GetDevices(cancellationToken);

            if (result is null)
            {
                return NotFound("Devices not found.");
            }

            return Ok(result);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, ExceptionMessage, nameof(GetDevices), ex.Message);
            return Problem("Unhandled exception occured.");
        }
    }
}
