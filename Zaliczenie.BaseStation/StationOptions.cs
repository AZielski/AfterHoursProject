namespace Zaliczenie.BaseStation;

public sealed class StationOptions
{
    public string Code { get; set; } = "WAW-SRO";
    public string Name { get; set; } = "Stacja testowa";
    public double Latitude { get; set; } = 52.2297;
    public double Longitude { get; set; } = 21.0122;
    public double? AltitudeM { get; set; } = 40;
    public double FaultProbability { get; set; } = 0.03;
}
