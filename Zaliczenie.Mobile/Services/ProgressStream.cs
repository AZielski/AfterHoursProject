namespace Zaliczenie.Mobile.Services;

internal sealed class ProgressStream(Stream inner, long totalBytes, IProgress<double>? progress)
    : Stream
{
    private long readSoFar;

    public override bool CanRead => true;
    public override bool CanSeek => false;
    public override bool CanWrite => false;
    public override long Length => totalBytes;
    public override long Position
    {
        get => readSoFar;
        set => throw new NotSupportedException();
    }

    public override int Read(byte[] buffer, int offset, int count)
    {
        return Report(inner.Read(buffer, offset, count));
    }

    public override async ValueTask<int> ReadAsync(
        Memory<byte> buffer,
        CancellationToken cancellationToken = default
    )
    {
        return Report(await inner.ReadAsync(buffer, cancellationToken));
    }

    public override Task<int> ReadAsync(
        byte[] buffer,
        int offset,
        int count,
        CancellationToken cancellationToken
    )
    {
        return ReadAsync(buffer.AsMemory(offset, count), cancellationToken).AsTask();
    }

    private int Report(int read)
    {
        readSoFar += read;

        if (totalBytes > 0)
        {
            progress?.Report((double)readSoFar / totalBytes);
        }

        return read;
    }

    public override void Flush() { }

    public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();

    public override void SetLength(long value) => throw new NotSupportedException();

    public override void Write(byte[] buffer, int offset, int count) =>
        throw new NotSupportedException();
}
