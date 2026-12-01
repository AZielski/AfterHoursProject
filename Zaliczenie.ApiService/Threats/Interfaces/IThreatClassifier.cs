using Zaliczenie.ApiService.Dto;

namespace Zaliczenie.ApiService.Threats.Interfaces;

public interface IThreatClassifier
{
    Task<ThreatSuggestion> ClassifyAsync(ThreatInput input, CancellationToken cancellationToken);
    Task<ThreatSuggestion> ClassifyTrackAsync(
        TrackThreatInput input,
        CancellationToken cancellationToken
    );
}
