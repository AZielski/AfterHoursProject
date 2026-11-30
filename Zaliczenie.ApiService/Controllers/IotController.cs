using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Zaliczenie.ApiService.Auth;
using Zaliczenie.ApiService.Services.Interfaces;
using Zaliczenie.Contracts;

namespace Zaliczenie.ApiService.Controllers;

[ApiController]
public sealed class IotController(IIotService service, ILogger<IotController> logger)
    : ControllerBase
{
    [AllowAnonymous]
    [HttpPost("/iot/messages")]
    public async Task<IActionResult> Receive(
        [FromBody] EncryptedEnvelope data,
        CancellationToken cancellationToken
    )
    {
        try
        {
            var error = await service.TryReceive(data, cancellationToken);

            if (error is null)
            {
                return Created();
            }

            // the reason helps when debugging a base station (wrong key, clock skew, replay...)
            return UnprocessableEntity(error);
        }
        catch (Exception ex)
        {
            logger.LogError(
                "Could not process request {requestName} exception: {exceptionMessage}",
                nameof(Receive),
                ex.Message
            );

            return Problem();
        }
    }

    [HttpGet("/panel/iot/devices/{id:int}/health")]
    [Authorize(AuthPolicies.Panel)]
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
                return NotFound();
            }

            return Ok(result);
        }
        catch (Exception ex)
        {
            logger.LogError(
                "Could not process request {requestName} exception: {exceptionMessage}",
                nameof(ShowHealth),
                ex.Message
            );

            return Problem();
        }
    }

    [HttpGet("/panel/iot/stations")]
    [Authorize(AuthPolicies.Panel)]
    public async Task<IActionResult> GetStations(CancellationToken cancellationToken)
    {
        try
        {
            var result = await service.GetStations(cancellationToken);

            if (result is null)
            {
                return NotFound();
            }

            return Ok(result);
        }
        catch (Exception ex)
        {
            logger.LogError(
                "Could not process request {requestName} exception: {exceptionMessage}",
                nameof(GetStations),
                ex.Message
            );

            return Problem();
        }
    }

    [HttpGet("/panel/iot/tracks")]
    [Authorize(AuthPolicies.Panel)]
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
                return NotFound();
            }

            return Ok(result);
        }
        catch (Exception ex)
        {
            logger.LogError(
                "Could not process request {requestName} exception: {exceptionMessage}",
                nameof(GetTracks),
                ex.Message
            );

            return Problem();
        }
    }

    [HttpGet("/panel/iot/tracks/{id:long}/classifications")]
    [Authorize(AuthPolicies.Panel)]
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
                return NotFound();
            }

            return Ok(result);
        }
        catch (Exception ex)
        {
            logger.LogError(
                "Could not process request {requestName} exception: {exceptionMessage}",
                nameof(GetTracksClassifications),
                ex.Message
            );

            return Problem();
        }
    }

    [HttpGet("/panel/iot/devices")]
    [Authorize(AuthPolicies.Panel)]
    public async Task<IActionResult> GetDevices(CancellationToken cancellationToken)
    {
        try
        {
            var result = await service.GetDevices(cancellationToken);

            if (result is null)
            {
                return NotFound();
            }

            return Ok(result);
        }
        catch (Exception ex)
        {
            logger.LogError(
                "Could not process request {requestName} exception: {exceptionMessage}",
                nameof(GetDevices),
                ex.Message
            );

            return Problem();
        }
    }
}
