using System.ComponentModel.DataAnnotations;

namespace Zaliczenie.ApiService.Data.Entities;

public class SensorDataSegment
{
    public long Id { get; set; }
    public int DeviceId { get; set; }
    public IotDevice Device { get; set; } = null!;
    public DateTime StartedAt { get; set; }
    public DateTime EndedAt { get; set; }

    [MaxLength(500)]
    public required string StorageUri { get; set; }

    [MaxLength(30)]
    public string EncryptionAlgo { get; set; } = "AES-256-GCM";

    [MaxLength(100)]
    public required string EncryptionKeyId { get; set; }

    [MaxLength(64)]
    public required string Sha256 { get; set; }
    public long? SizeBytes { get; set; }
    public string? Metadata { get; set; }
}
