using System.ComponentModel.DataAnnotations;
using Zaliczenie.ApiService.Enums;

namespace Zaliczenie.ApiService.Data.Entities;

public class TrackedObject
{
    public long Id { get; set; }
    public long? IncidentId { get; set; }
    public Incident? Incident { get; set; }

    [MaxLength(50)]
    public string? ObjectType { get; set; }
    public short? CurrentThreatLevel { get; set; }
    public TrackedObjectStatus Status { get; set; } = TrackedObjectStatus.Active;
    public DateTime FirstSeenAt { get; set; }
    public DateTime LastSeenAt { get; set; }
    public List<TrackPoint> TrackPoints { get; set; } = [];
    public List<Classification> Classifications { get; set; } = [];
}
