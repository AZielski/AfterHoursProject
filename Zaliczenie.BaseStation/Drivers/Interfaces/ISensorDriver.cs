using Zaliczenie.Contracts;

namespace Zaliczenie.BaseStation.Drivers.Interfaces;

public interface ISensorDriver
{
    string SerialNumber { get; }
    string DeviceType { get; }
    TimeSpan ReadInterval { get; }
    bool IsPowered { get; }

    DeviceRegistration Describe();
    Task<DeviceTelemetry> ReadAsync(CancellationToken cancellationToken);
    Task<DeviceHealth> SelfTestAsync(CancellationToken cancellationToken);
}
