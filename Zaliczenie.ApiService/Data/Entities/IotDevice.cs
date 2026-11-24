using System.ComponentModel.DataAnnotations;
using Zaliczenie.ApiService.Enums;

namespace Zaliczenie.ApiService.Data.Entities;

public class IotDevice
{
    public int Id { get; set; }
    public int BaseStationId { get; set; }
    public BaseStation BaseStation { get; set; } = null!;
    public IotDeviceType DeviceType { get; set; }

    [MaxLength(100)]
    public string? Manufacturer { get; set; }

    [MaxLength(100)]
    public string? Model { get; set; }

    [MaxLength(100)]
    public required string SerialNumber { get; set; }

    [MaxLength(100)]
    public string? DriverName { get; set; }

    [MaxLength(50)]
    public string? DriverVersion { get; set; }

    [MaxLength(50)]
    public string? FirmwareVersion { get; set; }

    [MaxLength(100)]
    public required string EncryptionKeyId { get; set; }
    public DeviceStatus Status { get; set; } = DeviceStatus.Offline;
    public DateTime? LastSeenAt { get; set; }
    public List<DeviceHealthReport> HealthReports { get; set; } = [];
    public List<SensorDataSegment> DataSegments { get; set; } = [];
    public List<SensorDetection> Detections { get; set; } = [];
}
