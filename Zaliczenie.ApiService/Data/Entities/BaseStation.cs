using System.ComponentModel.DataAnnotations;

namespace Zaliczenie.ApiService.Data.Entities;

public class BaseStation
{
    public int Id { get; set; }

    [MaxLength(30)]
    public required string Code { get; set; }

    [MaxLength(200)]
    public required string Name { get; set; }
    public double Latitude { get; set; }
    public double Longitude { get; set; }
    public float? AltitudeM { get; set; }

    [MaxLength(300)]
    public string? Address { get; set; }
    public bool IsActive { get; set; } = true;
    public DateOnly? InstalledAt { get; set; }
    public List<IotDevice> Devices { get; set; } = [];
}
