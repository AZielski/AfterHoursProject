namespace Zaliczenie.Contracts;

public sealed record ClassificationQueueItemDto(
    long Id,
    string Source,
    long? ReportId,
    long? TrackedObjectId,
    int AiLevel,
    double? AiConfidence,
    string[] AiReasons,
    string? Summary,
    long? ThumbnailMediaId,
    DateTime CreatedAtUtc,
    int? OfficerLevel,
    string? OfficerJustification,
    string? OfficerName,
    DateTime? ReviewedAtUtc
);
