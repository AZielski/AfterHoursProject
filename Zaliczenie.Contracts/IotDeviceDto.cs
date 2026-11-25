namespace Zaliczenie.Contracts;

public sealed record IotDeviceDto(
    int Id,
    string StationCode,
    string StationName,
    string DeviceType,
    string SerialNumber,
    string? Model,
    string? DriverName,
    string? DriverVersion,
    string Status,
    DateTime? LastSeenAtUtc,
    string? LastErrorCode,
    double? TemperatureC,
    double StationLatitude,
    double StationLongitude
);
