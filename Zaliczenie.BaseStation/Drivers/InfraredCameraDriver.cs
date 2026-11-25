using Zaliczenie.Contracts;

namespace Zaliczenie.BaseStation.Drivers;

public sealed class InfraredCameraDriver(string serial, FaultSimulator faults)
    : SimulatedSensorDriver(serial, faults)
{
    public override string DeviceType => IotDeviceTypes.CameraInfrared;
    public override TimeSpan ReadInterval => TimeSpan.FromSeconds(10);
    protected override string Manufacturer => "SimThermal";
    protected override string Model => "TH-640";
    protected override string DriverName => "thermal-sim";
    protected override string DriverVersion => "1.4.0";
    protected override string FirmwareVersion => "3.2.7";

    protected override (byte[]?, string?) CapturePayload() =>
        (RandomBytes(2048), "application/x-sim-thermal-frame");
}
