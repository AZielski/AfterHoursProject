using System.ComponentModel.DataAnnotations;
using Zaliczenie.ApiService.Enums;

namespace Zaliczenie.ApiService.Data.Entities;

public class User
{
    public Guid Id { get; set; }

    [MaxLength(100)]
    public required string IdentityProvider { get; set; }

    [MaxLength(255)]
    public required string ExternalSubject { get; set; }
    public UserRole Role { get; set; }

    [MaxLength(200)]
    public string? DisplayName { get; set; }

    [MaxLength(255)]
    public string? Email { get; set; }
    public bool IsActive { get; set; } = true;
    public DateTime CreatedAt { get; set; }
    public DateTime? LastLoginAt { get; set; }
    public List<Report> Reports { get; set; } = [];
}
