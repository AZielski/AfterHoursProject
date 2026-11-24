using System.ComponentModel.DataAnnotations;
using Zaliczenie.ApiService.Enums;

namespace Zaliczenie.ApiService.Data.Entities;

public class FieldVerification
{
    public long Id { get; set; }
    public long IncidentId { get; set; }
    public Incident Incident { get; set; } = null!;
    public long DecisionId { get; set; }
    public Decision Decision { get; set; } = null!;

    [MaxLength(200)]
    public required string AssignedUnit { get; set; }
    public DateTime OrderedAt { get; set; }
    public DateTime? ArrivedAt { get; set; }
    public DateTime? CompletedAt { get; set; }
    public FieldVerificationResult? Result { get; set; }
    public string? Notes { get; set; }
}
