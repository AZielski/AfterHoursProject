using Zaliczenie.Contracts;

namespace Zaliczenie.BaseStation.Drivers;

public sealed class VisibleCameraDriver(string serial, FaultSimulator faults)
    : SimulatedSensorDriver(serial, faults)
{
    public override string DeviceType => IotDeviceTypes.CameraVisible;
    public override TimeSpan ReadInterval => TimeSpan.FromSeconds(10);
    protected override string Manufacturer => "SimVision";
    protected override string Model => "SV-4K PTZ";
    protected override string DriverName => "onvif-sim";
    protected override string DriverVersion => "2.3.1";
    protected override string FirmwareVersion => "5.10.2";

    protected override (byte[]?, string?) CapturePayload() =>
        (RandomBytes(4096), "application/x-sim-video-frame");
}
