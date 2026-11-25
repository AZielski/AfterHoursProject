using Zaliczenie.Contracts;

namespace Zaliczenie.BaseStation.Drivers;

public sealed class RadarDriver(string serial, FaultSimulator faults)
    : SimulatedSensorDriver(serial, faults)
{
    public override string DeviceType => IotDeviceTypes.Radar;
    public override TimeSpan ReadInterval => TimeSpan.FromSeconds(2);
    protected override string Manufacturer => "SimRadar";
    protected override string Model => "DR-3D X-band";
    protected override string DriverName => "radar-sim";
    protected override string DriverVersion => "3.0.0";
    protected override string FirmwareVersion => "7.0.4";

    protected override (byte[]?, string?) CapturePayload() => (null, null);
}
