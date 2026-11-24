namespace Zaliczenie.ApiService.Data.Entities;

public class TrackPoint
{
    public long Id { get; set; }
    public long TrackedObjectId { get; set; }
    public TrackedObject TrackedObject { get; set; } = null!;
    public DateTime ObservedAt { get; set; }
    public double Latitude { get; set; }
    public double Longitude { get; set; }
    public float? AltitudeM { get; set; }
    public float? SpeedMps { get; set; }
    public float? HeadingDeg { get; set; }
    public long? DetectionId { get; set; }
    public SensorDetection? Detection { get; set; }
    public long? ReportId { get; set; }
    public Report? Report { get; set; }
}
