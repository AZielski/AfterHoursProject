namespace Zaliczenie.ApiService.Threats.Data;

public sealed record TrackThreatInput(
    DateTime FirstSeenAtUtc,
    double AvgSpeedMps,
    double MaxAltitudeM,
    double MinDistanceToStationM,
    int StationCount,
    int AcousticConfirmations,
    int VisualDroneConfirmations,
    int ThermalDroneConfirmations,
    int BirdIndications
);
