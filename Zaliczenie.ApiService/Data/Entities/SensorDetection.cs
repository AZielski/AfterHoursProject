namespace Zaliczenie.ApiService.Data.Entities;

public class SensorDetection
{
    public long Id { get; set; }
    public int DeviceId { get; set; }
    public IotDevice Device { get; set; } = null!;
    public long? SegmentId { get; set; }
    public SensorDataSegment? Segment { get; set; }
    public DateTime DetectedAt { get; set; }
    public double? Latitude { get; set; }
    public double? Longitude { get; set; }
    public float? AltitudeM { get; set; }
    public float? DistanceM { get; set; }
    public float? BearingDeg { get; set; }
    public float? SpeedMps { get; set; }
    public float? Confidence { get; set; }
    public string? Raw { get; set; }
}
