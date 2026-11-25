namespace Zaliczenie.Contracts;

public sealed record StationRegistration(
    string StationCode,
    string Name,
    double Latitude,
    double Longitude,
    double? AltitudeM,
    IReadOnlyList<DeviceRegistration> Devices
);
