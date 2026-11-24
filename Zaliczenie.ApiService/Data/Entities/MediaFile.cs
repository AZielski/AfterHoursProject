using System.ComponentModel.DataAnnotations;
using Zaliczenie.ApiService.Enums;

namespace Zaliczenie.ApiService.Data.Entities;

public class MediaFile
{
    public long Id { get; set; }
    public long? ReportId { get; set; }
    public Report? Report { get; set; }
    public long? SegmentId { get; set; }
    public SensorDataSegment? Segment { get; set; }
    public MediaKind MediaType { get; set; }

    [MaxLength(100)]
    public required string MimeType { get; set; }

    [MaxLength(500)]
    public required string StorageUri { get; set; }

    [MaxLength(500)]
    public string? ThumbnailUri { get; set; }
    public long SizeBytes { get; set; }
    public float? DurationS { get; set; }

    [MaxLength(64)]
    public required string Sha256 { get; set; }

    [MaxLength(100)]
    public required string EncryptionKeyId { get; set; }
    public DateTime? CapturedAt { get; set; }
    public DateTime UploadedAt { get; set; }
}
