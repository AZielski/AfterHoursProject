namespace Zaliczenie.ApiService.Threats;

public sealed record ThreatSuggestion(
    int Level,
    double Confidence,
    string ObjectType,
    IReadOnlyList<string> Reasons,
    string ModelName,
    string ModelVersion
);
