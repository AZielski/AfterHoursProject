namespace Zaliczenie.ApiService.Threats.Interfaces;

public interface IClassificationQueue
{
    ValueTask EnqueueAsync(long reportId, CancellationToken cancellationToken = default);
    ValueTask EnqueueTrackAsync(long trackId, CancellationToken cancellationToken = default);
}
