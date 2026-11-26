using Zaliczenie.BaseStation.Drivers.Data;
using Zaliczenie.Contracts;

namespace Zaliczenie.BaseStation.Drivers;

public sealed class DirectionalMicrophoneDriver(
    string serial,
    FaultSimulator faults,
    SensorContext context
) : SimulatedSensorDriver(serial, faults, context)
{
    private const double RangeM = 800;

    public override string DeviceType => IotDeviceTypes.DirectionalMicrophone;
    public override TimeSpan ReadInterval => TimeSpan.FromSeconds(5);
    protected override string Manufacturer => "SimAcoustic";
    protected override string Model => "DM-8 Array";
    protected override string DriverName => "acoustic-sim";
    protected override string DriverVersion => "0.9.7";
    protected override string FirmwareVersion => "1.1.0";

    protected override (byte[]?, string?) CapturePayload()
    {
        return (RandomBytes(8192), "application/x-sim-pcm");
    }

    protected override IReadOnlyList<SensorDetectionDto> Detect(DateTime atUtc)
    {
        return
        [
            .. TargetsInRange(atUtc, RangeM)
                .Where(v => v.Target.Kind == "drone")
                .Select(v => new SensorDetectionDto(
                    atUtc,
                    null,
                    null,
                    null,
                    null,
                    BearingDeg: (v.BearingDeg + Noise(5) + 360) % 360,
                    SpeedMps: null,
                    Confidence: Math.Clamp(0.9 - v.DistanceM / RangeM * 0.4, 0.4, 0.9),
                    Label: "drone_acoustic"
                )),
        ];
    }
}
