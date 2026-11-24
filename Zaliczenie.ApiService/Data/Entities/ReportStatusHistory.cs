using Zaliczenie.ApiService.Enums;

namespace Zaliczenie.ApiService.Data.Entities;

public class ReportStatusHistory
{
    public long Id { get; set; }
    public long ReportId { get; set; }
    public Report Report { get; set; } = null!;
    public ReportStatus? OldStatus { get; set; }
    public ReportStatus NewStatus { get; set; }
    public Guid? ChangedById { get; set; }
    public User? ChangedBy { get; set; }
    public DateTime ChangedAt { get; set; }
    public string? Comment { get; set; }
}
