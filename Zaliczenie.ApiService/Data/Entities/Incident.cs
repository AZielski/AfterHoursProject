using System.ComponentModel.DataAnnotations;
using Zaliczenie.ApiService.Enums;

namespace Zaliczenie.ApiService.Data.Entities;

public class Incident
{
    public long Id { get; set; }
    [MaxLength(30)] public required string CaseNumber { get; set; }        // np. "DR/2026/000123"
    public IncidentStatus Status { get; set; } = IncidentStatus.Open;
    public short? ThreatLevel { get; set; }
    public DateTime OpenedAt { get; set; }
    public Guid? OpenedById { get; set; }
    public User? OpenedBy { get; set; }
    public DateTime? ClosedAt { get; set; }
    public Guid? ClosedById { get; set; }
    public User? ClosedBy { get; set; }
    public string? ClosingSummary { get; set; }
    public List<Report> Reports { get; set; } = [];
    public List<TrackedObject> TrackedObjects { get; set; } = [];
    public List<Decision> Decisions { get; set; } = [];
    public List<Alert> Alerts { get; set; } = [];
    public List<FieldVerification> FieldVerifications { get; set; } = [];
    public List<NeutralizationPlan> NeutralizationPlans { get; set; } = [];
}