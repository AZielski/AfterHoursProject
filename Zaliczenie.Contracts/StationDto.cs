namespace Zaliczenie.Contracts;

public sealed record StationDto(
    string Code,
    string Name,
    double Latitude,
    double Longitude,
    int DevicesTotal,
    int DevicesOk
);
