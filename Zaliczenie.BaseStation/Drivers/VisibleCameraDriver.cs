using Zaliczenie.BaseStation.Drivers.Data;
using Zaliczenie.Contracts;

namespace Zaliczenie.BaseStation.Drivers;

public sealed class VisibleCameraDriver(string serial, FaultSimulator faults, SensorContext context)
    : SimulatedSensorDriver(serial, faults, context)
{
    private const double RangeM = 600;

    public override string DeviceType => IotDeviceTypes.CameraVisible;
    public override TimeSpan ReadInterval => TimeSpan.FromSeconds(10);
    protected override string Manufacturer => "SimVision";
    protected override string Model => "SV-4K PTZ";
    protected override string DriverName => "onvif-sim";
    protected override string DriverVersion => "2.3.1";
    protected override string FirmwareVersion => "5.10.2";

    protected override (byte[]?, string?) CapturePayload()
    {
        return (RandomBytes(4096), "application/x-sim-video-frame");
    }

    protected override IReadOnlyList<SensorDetectionDto> Detect(DateTime atUtc)
    {
        return !IsDaylight(atUtc)
            ? []
            : TargetsInRange(atUtc, RangeM)
                .Select(v => new SensorDetectionDto(
                    atUtc,
                    null,
                    null,
                    null,
                    null,
                    BearingDeg: (v.BearingDeg + Noise(2) + 360) % 360,
                    SpeedMps: null,
                    Confidence: Math.Clamp(0.95 - v.DistanceM / RangeM * 0.4, 0.4, 0.95),
                    Label: v.Target.Kind == "drone" ? "drone_visual" : "bird_visual"
                ))
                .ToList();
    }
}
