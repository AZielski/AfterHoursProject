namespace Zaliczenie.ApiService.Threats.Interfaces;

public interface IThreatClassifier
{
    Task<ThreatSuggestion> ClassifyAsync(ThreatInput input, CancellationToken cancellationToken);
}
