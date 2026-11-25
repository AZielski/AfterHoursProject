using System.Diagnostics;
using Zaliczenie.BaseStation.Drivers.Interfaces;
using Zaliczenie.Contracts;

namespace Zaliczenie.BaseStation.Drivers;

public abstract class SimulatedSensorDriver(string serialNumber, FaultSimulator faults)
    : ISensorDriver
{
    private double temperature = 25 + Random.Shared.NextDouble() * 10;

    public string SerialNumber { get; } = serialNumber;
    public abstract string DeviceType { get; }
    public abstract TimeSpan ReadInterval { get; }
    public bool IsPowered => !faults.IsPowerCut(SerialNumber);

    protected abstract string Manufacturer { get; }
    protected abstract string Model { get; }
    protected abstract string DriverName { get; }
    protected abstract string DriverVersion { get; }
    protected abstract string FirmwareVersion { get; }

    public DeviceRegistration Describe() =>
        new(
            SerialNumber,
            DeviceType,
            Manufacturer,
            Model,
            DriverName,
            DriverVersion,
            FirmwareVersion
        );

    public async Task<DeviceTelemetry> ReadAsync(CancellationToken cancellationToken)
    {
        var startedAt = DateTime.UtcNow;
        var (payload, contentType) = CapturePayload();
        await Task.Delay(Random.Shared.Next(20, 120), cancellationToken);

        return new DeviceTelemetry(
            DeviceType,
            startedAt,
            DateTime.UtcNow,
            payload is null ? null : Convert.ToBase64String(payload),
            contentType,
            Detect(startedAt)
        );
    }

    public async Task<DeviceHealth> SelfTestAsync(CancellationToken cancellationToken)
    {
        var stopwatch = Stopwatch.StartNew();
        await Task.Delay(Random.Shared.Next(5, 60), cancellationToken);
        temperature = Math.Clamp(temperature + Random.Shared.NextDouble() * 4 - 1.9, 15, 85);

        var fault = faults.RollSelfTest(SerialNumber);

        if (fault is null && temperature > 70)
        {
            fault = new FaultState(
                "Degraded",
                "OVERHEAT",
                $"Temperatura {temperature:F1} °C powyżej normy."
            );
        }

        return new DeviceHealth(
            DateTime.UtcNow,
            fault?.Status ?? "Ok",
            PowerOk: fault?.Status != "NoPower",
            Math.Round(temperature, 1),
            (int)stopwatch.ElapsedMilliseconds,
            fault?.ErrorCode,
            fault?.Details
        );
    }

    protected abstract (byte[]? Payload, string? ContentType) CapturePayload();

    protected virtual IReadOnlyList<SensorDetectionDto> Detect(DateTime atUtc) => [];

    protected static byte[] RandomBytes(int length)
    {
        var bytes = new byte[length];
        Random.Shared.NextBytes(bytes);
        return bytes;
    }
}
