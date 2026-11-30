using System.Security.Cryptography;
using Zaliczenie.ApiService.Dto;
using Zaliczenie.ApiService.Iot;
using Zaliczenie.ApiService.Repositories.Interfaces;
using Zaliczenie.ApiService.Services.Interfaces;
using Zaliczenie.Contracts;

namespace Zaliczenie.ApiService.Services;

public class IotService(
    ILogger<IotService> logger,
    IDeviceHealthReportsRepository deviceHealthReportsRepository,
    IotKeyProvider keys,
    ReplayGuard replayGuard,
    IotIngestionService ingestion,
    IBaseStationsRepository baseStationsRepository,
    ITrackedObjectsRepository trackedObjectsRepository,
    IClassificationRepository classificationRepository,
    IIotDevicesRepository iotDevicesRepository
) : IIotService
{
    private static readonly TimeSpan MaxClockSkew = TimeSpan.FromMinutes(2);

    public async Task<string?> TryReceive(
        EncryptedEnvelope data,
        CancellationToken cancellationToken
    )
    {
        if ((DateTime.UtcNow - data.SentAtUtc.ToUniversalTime()).Duration() > MaxClockSkew)
        {
            return "Znacznik czasu poza dopuszczalnym oknem (±2 min).";
        }

        try
        {
            return data.MessageType switch
            {
                IotMessageTypes.Register => await RegisterMessage(data, cancellationToken),
                IotMessageTypes.Telemetry => await TelemetryMessage(data, cancellationToken),
                IotMessageTypes.Health => await HealthMessage(data, cancellationToken),
                _ => $"Nieznany typ wiadomości: {data.MessageType}.",
            };
        }
        catch (CryptographicException ex)
        {
            logger.LogWarning(
                "IoT: ODRZUCONO wiadomość od {Sender} ({Type}) — nie można odszyfrować: {Error}",
                data.SenderId,
                data.MessageType,
                ex.Message
            );

            return "Nie można odszyfrować wiadomości — nieprawidłowy klucz albo dane zmienione w transmisji.";
        }
        catch (FormatException)
        {
            logger.LogInformation(
                "IoT: ODRZUCONO wiadomość od {Sender} ({Type}) - nieprawidłowy format.",
                data.SenderId,
                data.MessageType
            );

            return "Nieprawidłowe kodowanie Base64.";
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
        var result = await trackedObjectsRepository.GetRecentlySeen(
            DateTime.UtcNow.AddMinutes(-minutes),
            cancellationToken
        );

        return
        [
            .. result.Select(x => new TrackDto(
                x.Id,
                x.Status.ToString(),
                x.ObjectType,
                x.CurrentThreatLevel,
                x.FirstSeenAt,
                x.LastSeenAt,
                x.TrackPoints.OrderBy(o => o.ObservedAt).Last().Latitude,
                x.TrackPoints.OrderBy(o => o.ObservedAt).Last().Longitude,
                x.TrackPoints.OrderBy(o => o.ObservedAt).Last().AltitudeM,
                x.TrackPoints.OrderBy(o => o.ObservedAt).Last().SpeedMps,
                x.TrackPoints.OrderBy(o => o.ObservedAt).Last().HeadingDeg,
                x.TrackPoints.Count,
                [
                    .. x
                        .TrackPoints.Where(p => p.Detection != null)
                        .Select(s => s.Detection!.Device.BaseStation.Code),
                ],
                x.TrackPoints.Select(p => new[] { p.Latitude, p.Longitude }).ToList()
            )),
        ];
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

    private async Task<string?> RegisterMessage(
        EncryptedEnvelope data,
        CancellationToken cancellationToken
    )
    {
        var registration = IotEnvelopeCrypto.Open<StationRegistration>(data, keys.MasterKey);

        if (registration.StationCode != data.SenderId)
        {
            return "Kod stacji nie zgadza się z nadawcą.";
        }

        if (!replayGuard.TryRegister(data.SenderId, data.Nonce))
        {
            return "Powtórzona wiadomość.";
        }

        await ingestion.RegisterStationAsync(registration, cancellationToken);

        return null;
    }

    private async Task<string?> TelemetryMessage(
        EncryptedEnvelope data,
        CancellationToken cancellationToken
    )
    {
        var telemetry = IotEnvelopeCrypto.Open<DeviceTelemetry>(data, keys.MasterKey);

        if (!replayGuard.TryRegister(data.SenderId, data.Nonce))
        {
            return "Powtórzona wiadomość.";
        }

        if (!await ingestion.SaveTelemetryAsync(data, telemetry, cancellationToken))
        {
            return "Nieznane urządzenie — stacja musi się najpierw zarejestrować.";
        }

        return null;
    }

    private async Task<string?> HealthMessage(
        EncryptedEnvelope data,
        CancellationToken cancellationToken
    )
    {
        var health = IotEnvelopeCrypto.Open<DeviceHealth>(data, keys.MasterKey);

        if (!replayGuard.TryRegister(data.SenderId, data.Nonce))
        {
            return "Powtórzona wiadomość.";
        }

        if (!await ingestion.SaveHealthAsync(data.SenderId, health, cancellationToken))
        {
            return "Nieznane urządzenie — stacja musi się najpierw zarejestrować.";
        }

        return null;
    }
}
