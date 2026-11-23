using System.ComponentModel.DataAnnotations;
using Zaliczenie.ApiService.Enums;

namespace Zaliczenie.ApiService.Data.Entities;

public class Classification
{
    public long Id { get; set; }
    public long? TrackedObjectId { get; set; }
    public TrackedObject? TrackedObject { get; set; }
    public long? ReportId { get; set; }
    public Report? Report { get; set; }
    public short ThreatLevel { get; set; }                    // 0–4
    [MaxLength(50)] public string? ObjectType { get; set; }
    public ClassificationSource Source { get; set; }
    [MaxLength(100)] public string? AiModelName { get; set; }
    [MaxLength(50)]  public string? AiModelVersion { get; set; }
    public float? Confidence { get; set; }                    // 0–1
    public Guid? OfficerId { get; set; }
    public User? Officer { get; set; }
    public long? BasedOnAiId { get; set; }
    public Classification? BasedOnAi { get; set; }
    public string? Justification { get; set; }
    public DateTime CreatedAt { get; set; }
}
