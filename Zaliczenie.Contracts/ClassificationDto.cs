namespace Zaliczenie.Contracts;

public sealed record ClassificationDto(
    long Id,
    int ThreatLevel,
    string? ObjectType,
    string Source,
    double? Confidence,
    string? AiModel,
    string? OfficerName,
    long? BasedOnAiId,
    string? Justification,
    DateTime CreatedAtUtc
);
