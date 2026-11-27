namespace Zaliczenie.ApiService.Dto;

/// <summary>
/// AI classification together with the officer review based on it (if any).
/// </summary>
public sealed record ClassificationQueueRow(
    long Id,
    long? ReportId,
    long? TrackedObjectId,
    short AiLevel,
    float? AiConfidence,
    string? AiJustification,
    string? ReportDescription,
    long? ThumbnailMediaId,
    DateTime CreatedAt,
    short? OfficerLevel,
    string? OfficerJustification,
    string? OfficerName,
    DateTime? ReviewedAt
);
