using System.ComponentModel.DataAnnotations;
using Zaliczenie.ApiService.Enums;

namespace Zaliczenie.ApiService.Data.Entities;

public class NeutralizationPlan
{
    public long Id { get; set; }
    public long IncidentId { get; set; }
    public Incident Incident { get; set; } = null!;
    public long TrackedObjectId { get; set; }
    public TrackedObject TrackedObject { get; set; } = null!;

    [MaxLength(50)]
    public required string Method { get; set; }
    public string? Parameters { get; set; }
    public double? SafeZoneLat { get; set; }
    public double? SafeZoneLon { get; set; }
    public float? SafeZoneRadiusM { get; set; }
    public string? RiskAssessment { get; set; }
    public NeutralizationStatus Status { get; set; } = NeutralizationStatus.Draft;
    public Guid? PreparedById { get; set; }
    public User? PreparedBy { get; set; }
    public Guid? ApprovedById { get; set; }
    public User? ApprovedBy { get; set; }
    public long? ApprovalDecisionId { get; set; }
    public Decision? ApprovalDecision { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime? ExecutedAt { get; set; }
}
