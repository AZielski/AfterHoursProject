using System.ComponentModel.DataAnnotations;
using Zaliczenie.ApiService.Enums;

namespace Zaliczenie.ApiService.Data.Entities;

public class DeviceHealthReport
{
    public long Id { get; set; }
    public int DeviceId { get; set; }
    public IotDevice Device { get; set; } = null!;
    public DateTime TestedAt { get; set; }
    public HealthStatus Status { get; set; }
    public bool? PowerOk { get; set; }
    public float? TemperatureC { get; set; }
    public int? LatencyMs { get; set; }

    [MaxLength(50)]
    public string? ErrorCode { get; set; }
    public string? Details { get; set; }
}
