namespace Zaliczenie.Contracts;

public sealed record ClassifyReportRequest(
    int ThreatLevel,
    string? ObjectType,
    string Justification,
    long? BasedOnAiId
);
