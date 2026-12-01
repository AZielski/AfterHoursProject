using System.Threading.Channels;
using Zaliczenie.ApiService.Threats.Data;
using Zaliczenie.ApiService.Threats.Interfaces;

namespace Zaliczenie.ApiService.Threats;

public sealed class ClassificationQueue : IClassificationQueue
{
    private readonly Channel<ClassificationJob> channel = Channel.CreateBounded<ClassificationJob>(
        new BoundedChannelOptions(1000) { FullMode = BoundedChannelFullMode.Wait }
    );

    public ValueTask EnqueueAsync(long reportId, CancellationToken cancellationToken = default)
    {
        return channel.Writer.WriteAsync(new ClassificationJob(reportId, null), cancellationToken);
    }

    public ValueTask EnqueueTrackAsync(long trackId, CancellationToken cancellationToken = default)
    {
        return channel.Writer.WriteAsync(new ClassificationJob(null, trackId), cancellationToken);
    }

    public IAsyncEnumerable<ClassificationJob> ReadAllAsync(CancellationToken cancellationToken)
    {
        return channel.Reader.ReadAllAsync(cancellationToken);
    }
}
