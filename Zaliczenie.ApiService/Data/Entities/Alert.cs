using Zaliczenie.ApiService.Enums;

namespace Zaliczenie.ApiService.Data.Entities;

public class Alert
{
    public long Id { get; set; }
    public long? IncidentId { get; set; }
    public Incident? Incident { get; set; }
    public long? TrackedObjectId { get; set; }
    public TrackedObject? TrackedObject { get; set; }
    public long ClassificationId { get; set; }
    public Classification Classification { get; set; } = null!;
    public short ThreatLevel { get; set; }                    // 3–4
    public AlertStatus Status { get; set; } = AlertStatus.New;
    public DateTime CreatedAt { get; set; }
    public Guid? AcknowledgedById { get; set; }
    public User? AcknowledgedBy { get; set; }
    public DateTime? AcknowledgedAt { get; set; }
    public DateTime? ResolvedAt { get; set; }
}
