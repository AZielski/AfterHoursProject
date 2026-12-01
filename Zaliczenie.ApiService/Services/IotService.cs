using System.Security.Cryptography;
using Microsoft.AspNetCore.Mvc;
using Zaliczenie.ApiService.Dto;
using Zaliczenie.ApiService.Enums;
using Zaliczenie.ApiService.Iot;
using Zaliczenie.ApiService.Repositories.Interfaces;
using Zaliczenie.ApiService.Services.Interfaces;
using Zaliczenie.Contracts;

namespace Zaliczenie.ApiService.Services;

public class IotService(
    [FromServices] ILogger<IotService> logger,
    [FromServices] IDeviceHealthReportsRepository deviceHealthReportsRepository,
    [FromServices] IotKeyProvider keys,
    [FromServices] ReplayGuard replayGuard,
    [FromServices] IotIngestionService ingestion,
    [FromServices] IBaseStationsRepository baseStationsRepository,
    [FromServices] ITrackedObjectsRepository trackedObjectsRepository,
    [FromServices] IClassificationRepository classificationRepository,
    [FromServices] IIotDevicesRepository iotDevicesRepository
) : IIotService
{
    private static readonly TimeSpan MaxClockSkew = TimeSpan.FromMinutes(2);

    public async Task<IotServiceResultStatus> TryReceive(
        EncryptedEnvelope data,
        CancellationToken cancellationToken
    )
    {
        if ((DateTime.UtcNow - data.SentAtUtc.ToUniversalTime()).Duration() > MaxClockSkew)
        {
            return IotServiceResultStatus.BadTime;
        }

        try
        {
            return data.MessageType switch
            {
                IotMessageTypes.Register => await RegisterMessage(data, cancellationToken),
                IotMessageTypes.Telemetry => await TelemetryMessage(data, cancellationToken),
                IotMessageTypes.Health => await HealthMessage(data, cancellationToken),
                _ => IotServiceResultStatus.UknownMessageType,
            };
        }
        catch (CryptographicException ex)
        {
            logger.LogError(
                ex,
                "IoT: ODRZUCONO wiadomość od {Sender} ({Type}) — nie można odszyfrować: {Error}",
                data.SenderId,
                data.MessageType,
                ex.Message
            );

            return IotServiceResultStatus.CannotDecipher;
        }
        catch (FormatException ex)
        {
            logger.LogError(
                ex,
                "IoT: ODRZUCONO wiadomość od {Sender} ({Type}) - nieprawidłowy format.",
                data.SenderId,
                data.MessageType
            );

            return IotServiceResultStatus.NotCorrectFormat;
        }
    }

    public async Task<List<DeviceHealthDto>> GetHealth(
        int id,
        int? take,
        CancellationToken cancellationToken
    )
    {
        var rows = await deviceHealthReportsRepository.GetHealthData(
            id,
            take ?? 20,
            cancellationToken
        );

        return [.. rows.Select(DeviceHealthDataDto.ToDeviceHealth)];
    }

    public async Task<List<StationDto>> GetStations(CancellationToken cancellationToken)
    {
        return await baseStationsRepository.GetBaseStations(cancellationToken);
    }

    public async Task<List<TrackDto>> GetTracks(int minutes, CancellationToken cancellationToken)
    {
        minutes = Math.Clamp(minutes, 1, 24 * 60);

        return await trackedObjectsRepository.GetRecentlySeen(
            DateTime.UtcNow.AddMinutes(-minutes),
            cancellationToken
        );
    }

    public async Task<List<ClassificationDto>> GetTracksClassifications(
        long id,
        CancellationToken cancellationToken
    )
    {
        return await classificationRepository.TrackClassifications(id, cancellationToken);
    }

    public async Task<List<IotDeviceDto>> GetDevices(CancellationToken cancellationToken)
    {
        var query = await iotDevicesRepository.GetIotDevices(cancellationToken);

        return
        [
            .. query.Select(x => new IotDeviceDto(
                x.Id,
                x.BaseStation.Code,
                x.BaseStation.Name,
                x.DeviceType.ToString(),
                x.SerialNumber,
                x.Model,
                x.DriverName,
                x.DriverVersion,
                x.Status.ToString(),
                x.LastSeenAt,
                x.HealthReports.OrderByDescending(h => h.TestedAt)
                    .Select(h => h.ErrorCode)
                    .FirstOrDefault(),
                x.HealthReports.OrderByDescending(h => h.TestedAt)
                    .Select(h => (double?)h.TemperatureC)
                    .FirstOrDefault(),
                x.BaseStation.Latitude,
                x.BaseStation.Longitude
            )),
        ];
    }

    private async Task<IotServiceResultStatus> RegisterMessage(
        EncryptedEnvelope data,
        CancellationToken cancellationToken
    )
    {
        var registration = IotEnvelopeCrypto.Open<StationRegistration>(data, keys.MasterKey);

        if (registration.StationCode != data.SenderId)
        {
            return IotServiceResultStatus.BadRequest;
        }

        if (!replayGuard.TryRegister(data.SenderId, data.Nonce))
        {
            return IotServiceResultStatus.Conflict;
        }

        await ingestion.RegisterStationAsync(registration, cancellationToken);

        return IotServiceResultStatus.Ok;
    }

    private async Task<IotServiceResultStatus> TelemetryMessage(
        EncryptedEnvelope data,
        CancellationToken cancellationToken
    )
    {
        var telemetry = IotEnvelopeCrypto.Open<DeviceTelemetry>(data, keys.MasterKey);

        if (!replayGuard.TryRegister(data.SenderId, data.Nonce))
        {
            return IotServiceResultStatus.Conflict;
        }

        if (!await ingestion.SaveTelemetryAsync(data, telemetry, cancellationToken))
        {
            return IotServiceResultStatus.BadRequest;
        }

        return IotServiceResultStatus.Ok;
    }

    private async Task<IotServiceResultStatus> HealthMessage(
        EncryptedEnvelope data,
        CancellationToken cancellationToken
    )
    {
        var health = IotEnvelopeCrypto.Open<DeviceHealth>(data, keys.MasterKey);

        if (!replayGuard.TryRegister(data.SenderId, data.Nonce))
        {
            return IotServiceResultStatus.Conflict;
        }

        if (!await ingestion.SaveHealthAsync(data.SenderId, health, cancellationToken))
        {
            return IotServiceResultStatus.BadRequest;
        }

        return IotServiceResultStatus.Ok;
    }
}
