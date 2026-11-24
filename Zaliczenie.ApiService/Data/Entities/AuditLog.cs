using System.ComponentModel.DataAnnotations;
using System.Net;

namespace Zaliczenie.ApiService.Data.Entities;

public class AuditLog
{
    public long Id { get; set; }
    public Guid? UserId { get; set; }
    public User? User { get; set; }

    [MaxLength(50)]
    public required string Action { get; set; }

    [MaxLength(50)]
    public required string EntityType { get; set; }

    [MaxLength(50)]
    public required string EntityId { get; set; }
    public DateTime OccurredAt { get; set; }
    public IPAddress? IpAddress { get; set; }
    public string? Details { get; set; }
}
