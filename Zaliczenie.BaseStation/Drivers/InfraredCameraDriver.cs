using Zaliczenie.BaseStation.Drivers.Data;
using Zaliczenie.Contracts;

namespace Zaliczenie.BaseStation.Drivers;

public sealed class InfraredCameraDriver(
    string serial,
    FaultSimulator faults,
    SensorContext context
) : SimulatedSensorDriver(serial, faults, context)
{
    private const double RangeM = 800;

    public override string DeviceType => IotDeviceTypes.CameraInfrared;
    public override TimeSpan ReadInterval => TimeSpan.FromSeconds(10);
    protected override string Manufacturer => "SimThermal";
    protected override string Model => "TH-640";
    protected override string DriverName => "thermal-sim";
    protected override string DriverVersion => "1.4.0";
    protected override string FirmwareVersion => "3.2.7";

    protected override (byte[]?, string?) CapturePayload()
    {
        return (RandomBytes(2048), "application/x-sim-thermal-frame");
    }

    protected override IReadOnlyList<SensorDetectionDto> Detect(DateTime atUtc)
    {
        return
        [
            .. TargetsInRange(atUtc, RangeM)
                .Select(v => new SensorDetectionDto(
                    atUtc,
                    null,
                    null,
                    null,
                    null,
                    BearingDeg: (v.BearingDeg + Noise(3) + 360) % 360,
                    SpeedMps: null,
                    Confidence: Math.Clamp(0.9 - v.DistanceM / RangeM * 0.4, 0.4, 0.9),
                    Label: v.Target.Kind == "drone" ? "thermal_drone" : "thermal_bird"
                )),
        ];
    }
}
