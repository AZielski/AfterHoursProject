using Zaliczenie.BaseStation.Drivers.Data;
using Zaliczenie.Contracts;

namespace Zaliczenie.BaseStation.Drivers;

public sealed class RadarDriver(string serial, FaultSimulator faults, SensorContext context)
    : SimulatedSensorDriver(serial, faults, context)
{
    private const double RangeM = 3000;

    public override string DeviceType => IotDeviceTypes.Radar;
    public override TimeSpan ReadInterval => TimeSpan.FromSeconds(2);
    protected override string Manufacturer => "SimRadar";
    protected override string Model => "DR-3D X-band";
    protected override string DriverName => "radar-sim";
    protected override string DriverVersion => "3.0.0";
    protected override string FirmwareVersion => "7.0.4";

    protected override (byte[]?, string?) CapturePayload()
    {
        return (null, null);
    }

    protected override IReadOnlyList<SensorDetectionDto> Detect(DateTime atUtc)
    {
        return
        [
            .. TargetsInRange(atUtc, RangeM)
                .Select(v =>
                {
                    var (Lat, Lon) = GeoMath.Offset(
                        v.Target.Latitude,
                        v.Target.Longitude,
                        Random.Shared.NextDouble() * 360,
                        Math.Abs(Noise(15))
                    );
                    return new SensorDetectionDto(
                        atUtc,
                        Lat,
                        Lon,
                        AltitudeM: v.Target.AltitudeM + Noise(5),
                        DistanceM: v.DistanceM,
                        BearingDeg: v.BearingDeg,
                        SpeedMps: Math.Max(0, v.Target.SpeedMps + Noise(0.5)),
                        Confidence: Math.Clamp(
                            0.97 - v.DistanceM / RangeM * 0.4 + Noise(0.03),
                            0.4,
                            0.99
                        ),
                        Label: "radar"
                    );
                }),
        ];
    }
}
