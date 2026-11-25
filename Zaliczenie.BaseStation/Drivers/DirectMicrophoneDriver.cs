using Zaliczenie.Contracts;

namespace Zaliczenie.BaseStation.Drivers;

public sealed class DirectionalMicrophoneDriver(string serial, FaultSimulator faults)
    : SimulatedSensorDriver(serial, faults)
{
    public override string DeviceType => IotDeviceTypes.DirectionalMicrophone;
    public override TimeSpan ReadInterval => TimeSpan.FromSeconds(5);
    protected override string Manufacturer => "SimAcoustic";
    protected override string Model => "DM-8 Array";
    protected override string DriverName => "acoustic-sim";
    protected override string DriverVersion => "0.9.7";
    protected override string FirmwareVersion => "1.1.0";

    protected override (byte[]?, string?) CapturePayload() =>
        (RandomBytes(8192), "application/x-sim-pcm");
}
