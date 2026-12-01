using System.Text.Json;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;
using Zaliczenie.ApiService.Data;
using Zaliczenie.ApiService.Data.Entities;
using Zaliczenie.ApiService.Enums;
using Zaliczenie.ApiService.Hubs;
using Zaliczenie.ApiService.Hubs.Interfaces;
using Zaliczenie.ApiService.Services.Interfaces;
using Zaliczenie.ApiService.Storage.Interfaces;
using Zaliczenie.Contracts;

namespace Zaliczenie.ApiService.Iot;

public class IotIngestionService(
    AppDbContext db,
    IMediaStorage storage,
    IHubContext<ReportsHub, IReportsHubClient> hub,
    ILogger<IotIngestionService> logger,
    ITrackingService tracking
)
{
    public async Task RegisterStationAsync(StationRegistration registration, CancellationToken ct)
    {
        var station = await db
            .BaseStations.Include(s => s.Devices)
            .SingleOrDefaultAsync(s => s.Code == registration.StationCode, ct);

        if (station is null)
        {
            station = new BaseStation
            {
                Code = registration.StationCode,
                Name = registration.Name,
                InstalledAt = DateOnly.FromDateTime(DateTime.UtcNow),
            };
            db.BaseStations.Add(station);
        }

        station.Name = registration.Name;
        station.Latitude = registration.Latitude;
        station.Longitude = registration.Longitude;
        station.AltitudeM = (float?)registration.AltitudeM;
        station.IsActive = true;

        foreach (var d in registration.Devices)
        {
            if (!Enum.TryParse<IotDeviceType>(d.DeviceType, out var type))
            {
                logger.LogWarning(
                    "IoT: nieznany typ urządzenia {Type} ({Serial})",
                    d.DeviceType,
                    d.SerialNumber
                );

                continue;
            }

            var device = station.Devices.FirstOrDefault(x => x.SerialNumber == d.SerialNumber);

            if (device is null)
            {
                device = new IotDevice
                {
                    SerialNumber = d.SerialNumber,
                    EncryptionKeyId = $"{IotEnvelopeCrypto.KeyIdV1}:{d.SerialNumber}",
                };

                station.Devices.Add(device);
            }

            device.DeviceType = type;
            device.Manufacturer = d.Manufacturer;
            device.Model = d.Model;
            device.DriverName = d.DriverName;
            device.DriverVersion = d.DriverVersion;
            device.FirmwareVersion = d.FirmwareVersion;
            device.LastSeenAt = DateTime.UtcNow;
        }

        await db.SaveChangesAsync(ct);
        if (logger.IsEnabled(LogLevel.Information))
        {
            logger.LogInformation(
                "IoT: stacja {Code} zarejestrowana ({Count} urządzeń)",
                registration.StationCode,
                registration.Devices.Count
            );
        }
    }

    public async Task<bool> SaveTelemetryAsync(
        EncryptedEnvelope envelope,
        DeviceTelemetry telemetry,
        CancellationToken ct
    )
    {
        var device = await db.IotDevices.SingleOrDefaultAsync(
            d => d.SerialNumber == envelope.SenderId,
            ct
        );

        if (device is null)
        {
            return false;
        }

        device.LastSeenAt = DateTime.UtcNow;
        var cameBack = device.Status == DeviceStatus.Offline;

        if (cameBack)
        {
            device.Status = DeviceStatus.Online;
        }

        SensorDataSegment? segment = null;

        if (telemetry.PayloadBase64 is not null)
        {
            await using var stream = new MemoryStream(
                JsonSerializer.SerializeToUtf8Bytes(envelope, JsonSerializerOptions.Web)
            );
            var stored = await storage.SaveAsync(stream, ".iotenc", ct);

            segment = new SensorDataSegment
            {
                DeviceId = device.Id,
                StartedAt = telemetry.StartedAtUtc,
                EndedAt = telemetry.EndedAtUtc,
                StorageUri = stored.StorageUri,
                EncryptionAlgo = "AES-256-GCM",
                EncryptionKeyId = device.EncryptionKeyId,
                Sha256 = stored.Sha256,
                SizeBytes = stored.SizeBytes,
                Metadata = JsonSerializer.Serialize(
                    new { telemetry.PayloadContentType, detections = telemetry.Detections.Count }
                ),
            };
            db.SensorDataSegments.Add(segment);
        }

        var added = new List<SensorDetection>();
        foreach (var detection in telemetry.Detections)
        {
            var entity = new SensorDetection
            {
                DeviceId = device.Id,
                Segment = segment,
                DetectedAt = detection.DetectedAtUtc,
                Latitude = detection.Latitude,
                Longitude = detection.Longitude,
                AltitudeM = (float?)detection.AltitudeM,
                DistanceM = (float?)detection.DistanceM,
                BearingDeg = (float?)detection.BearingDeg,
                SpeedMps = (float?)detection.SpeedMps,
                Confidence = (float)detection.Confidence,
                Raw = JsonSerializer.Serialize(new { detection.Label }),
            };
            db.SensorDetections.Add(entity);
            added.Add(entity);
        }

        await db.SaveChangesAsync(ct);

        if (device.DeviceType == IotDeviceType.Radar && added.Count > 0)
        {
            await tracking.AssociateAsync(added, ct);
        }

        if (cameBack)
        {
            await NotifyDeviceAsync(device.Id);
        }

        return true;
    }

    public async Task<bool> SaveHealthAsync(
        string serialNumber,
        DeviceHealth health,
        CancellationToken ct
    )
    {
        var device = await db.IotDevices.SingleOrDefaultAsync(
            d => d.SerialNumber == serialNumber,
            ct
        );

        if (device is null)
        {
            return false;
        }

        if (!Enum.TryParse<HealthStatus>(health.Status, out var healthStatus))
        {
            healthStatus = HealthStatus.Fault;
        }

        db.DeviceHealthReports.Add(
            new DeviceHealthReport
            {
                DeviceId = device.Id,
                TestedAt = health.TestedAtUtc,
                Status = healthStatus,
                PowerOk = health.PowerOk,
                TemperatureC = (float?)health.TemperatureC,
                LatencyMs = health.LatencyMs,
                ErrorCode = health.ErrorCode,
                Details = health.Details is null
                    ? null
                    : JsonSerializer.Serialize(new { message = health.Details }),
            }
        );

        device.LastSeenAt = DateTime.UtcNow;
        var oldStatus = device.Status;
        device.Status = ToDeviceStatus(healthStatus);

        await db.SaveChangesAsync(ct);

        if (oldStatus != device.Status)
        {
            var level =
                device.Status == DeviceStatus.Online ? LogLevel.Information : LogLevel.Warning;

            if (logger.IsEnabled(level))
            {
                logger.Log(
                    level,
                    "IoT: {Serial} {Old} → {New} {Error}",
                    serialNumber,
                    oldStatus,
                    device.Status,
                    health.ErrorCode
                );
            }

            await NotifyDeviceAsync(device.Id);
        }

        return true;
    }

    public async Task MarkSilentDevicesAsync(TimeSpan silence, CancellationToken ct)
    {
        var threshold = DateTime.UtcNow - silence;

        var silent = await db
            .IotDevices.Where(d =>
                d.Status != DeviceStatus.Offline
                && d.Status != DeviceStatus.Maintenance
                && (d.LastSeenAt == null || d.LastSeenAt < threshold)
            )
            .ToListAsync(ct);

        if (silent.Count == 0)
        {
            return;
        }

        foreach (var device in silent)
        {
            device.Status = DeviceStatus.Offline;
            db.DeviceHealthReports.Add(
                new DeviceHealthReport
                {
                    DeviceId = device.Id,
                    TestedAt = DateTime.UtcNow,
                    Status = HealthStatus.NoResponse,
                    ErrorCode = "NO_RESPONSE",
                    Details = JsonSerializer.Serialize(
                        new
                        {
                            message = $"Brak sygnału od ponad {silence.TotalSeconds:F0} s (wykryte przez centrum).",
                        }
                    ),
                }
            );
        }

        await db.SaveChangesAsync(ct);

        foreach (var device in silent)
        {
            logger.LogWarning(
                "IoT: {Serial} nie odpowiada — oznaczono jako Offline",
                device.SerialNumber
            );

            await NotifyDeviceAsync(device.Id);
        }
    }

    public static IQueryable<IotDeviceDto> DevicesQuery(IQueryable<IotDevice> devices) =>
        devices.Select(d => new IotDeviceDto(
            d.Id,
            d.BaseStation.Code,
            d.BaseStation.Name,
            d.DeviceType.ToString(),
            d.SerialNumber,
            d.Model,
            d.DriverName,
            d.DriverVersion,
            d.Status.ToString(),
            d.LastSeenAt,
            d.HealthReports.OrderByDescending(h => h.TestedAt)
                .Select(h => h.ErrorCode)
                .FirstOrDefault(),
            d.HealthReports.OrderByDescending(h => h.TestedAt)
                .Select(h => (double?)h.TemperatureC)
                .FirstOrDefault(),
            d.BaseStation.Latitude,
            d.BaseStation.Longitude
        ));

    private async Task NotifyDeviceAsync(int deviceId)
    {
        try
        {
            var dto = await DevicesQuery(db.IotDevices.Where(d => d.Id == deviceId)).SingleAsync();
            await hub.Clients.All.DeviceStatusChanged(dto);
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Nie udało się powiadomić panelu o urządzeniu {Id}", deviceId);
        }
    }

    private static DeviceStatus ToDeviceStatus(HealthStatus status) =>
        status switch
        {
            HealthStatus.Ok => DeviceStatus.Online,
            HealthStatus.Degraded => DeviceStatus.Degraded,
            HealthStatus.Fault => DeviceStatus.Fault,
            HealthStatus.NoPower => DeviceStatus.NoPower,
            _ => DeviceStatus.Offline,
        };
}
