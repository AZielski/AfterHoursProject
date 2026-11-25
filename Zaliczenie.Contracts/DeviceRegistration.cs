namespace Zaliczenie.Contracts;

public sealed record DeviceRegistration(
    string SerialNumber,
    string DeviceType,
    string Manufacturer,
    string Model,
    string DriverName,
    string DriverVersion,
    string FirmwareVersion
);
