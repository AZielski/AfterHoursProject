using Zaliczenie.ApiService.Enums;

namespace Zaliczenie.ApiService.Data.Entities;

public class Decision
{
    public long Id { get; set; }
    public long IncidentId { get; set; }
    public Incident Incident { get; set; } = null!;
    public long? ReportId { get; set; }
    public Report? Report { get; set; }
    public Guid OperatorId { get; set; }
    public User Operator { get; set; } = null!;
    public DecisionType DecisionType { get; set; }
    public required string Justification { get; set; }
    public DateTime DecidedAt { get; set; }
}
