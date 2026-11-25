namespace Zaliczenie.ApiService.Threats.Interfaces;

public interface IClassificationQueue
{
    ValueTask EnqueueAsync(long reportId, CancellationToken cancellationToken = default);
}
