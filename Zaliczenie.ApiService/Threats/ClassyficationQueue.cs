using System.Threading.Channels;
using Zaliczenie.ApiService.Threats.Interfaces;

namespace Zaliczenie.ApiService.Threats;

public sealed class ClassificationQueue : IClassificationQueue
{
    private readonly Channel<long> channel = Channel.CreateBounded<long>(
        new BoundedChannelOptions(1000) { FullMode = BoundedChannelFullMode.Wait }
    );

    public ValueTask EnqueueAsync(long reportId, CancellationToken cancellationToken = default) =>
        channel.Writer.WriteAsync(reportId, cancellationToken);

    public IAsyncEnumerable<long> ReadAllAsync(CancellationToken cancellationToken) =>
        channel.Reader.ReadAllAsync(cancellationToken);
}
