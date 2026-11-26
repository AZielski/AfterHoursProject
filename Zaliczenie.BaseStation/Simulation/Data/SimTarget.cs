namespace Zaliczenie.BaseStation.Simulation.Data;

public sealed record SimTarget(
    string Id,
    string Kind,
    double Latitude,
    double Longitude,
    double AltitudeM,
    double SpeedMps,
    double HeadingDeg
);
