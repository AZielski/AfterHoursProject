namespace Zaliczenie.ApiService.Dto;

public sealed record ThreatInput(
    string? Description,
    DateTime ReportedAtUtc,
    bool HasVideo,
    bool LocationFromMockProvider,
    int IndependentWitnessesNearby,
    bool ConfirmedBySensors
);
