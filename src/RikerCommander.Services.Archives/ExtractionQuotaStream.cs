using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;

namespace RikerCommander.Services.Archives;

/// <summary>
/// A write-only wrapper that checks cancellation and enforces both per-entry
/// and aggregate extraction limits even when an archive reports an incorrect
/// or unknown uncompressed size.
/// </summary>
internal sealed class ExtractionQuotaStream : Stream
{
    private readonly Stream _inner;
    private readonly long _maxEntryBytes;
    private readonly Func<long> _getTotalBytes;
    private readonly Action<long> _addTotalBytes;
    private readonly long _maxTotalBytes;
    private readonly CancellationToken _cancellationToken;
    private long _entryBytes;

    public ExtractionQuotaStream(
        Stream inner,
        long maxEntryBytes,
        Func<long> getTotalBytes,
        Action<long> addTotalBytes,
        long maxTotalBytes,
        CancellationToken cancellationToken)
    {
        _inner = inner ?? throw new ArgumentNullException(nameof(inner));
        _maxEntryBytes = maxEntryBytes;
        _getTotalBytes = getTotalBytes ?? throw new ArgumentNullException(nameof(getTotalBytes));
        _addTotalBytes = addTotalBytes ?? throw new ArgumentNullException(nameof(addTotalBytes));
        _maxTotalBytes = maxTotalBytes;
        _cancellationToken = cancellationToken;
    }

    public override bool CanRead => false;
    public override bool CanSeek => false;
    public override bool CanWrite => _inner.CanWrite;
    public override long Length => _entryBytes;

    public override long Position
    {
        get => _entryBytes;
        set => throw new NotSupportedException();
    }

    public override void Flush() => _inner.Flush();

    public override Task FlushAsync(CancellationToken cancellationToken) =>
        _inner.FlushAsync(cancellationToken);

    public override void Write(byte[] buffer, int offset, int count)
    {
        CheckWrite(count);
        _inner.Write(buffer, offset, count);
        CommitWrite(count);
    }

    public override async Task WriteAsync(
        byte[] buffer,
        int offset,
        int count,
        CancellationToken cancellationToken)
    {
        CheckWrite(count);
        using var linkedCancellation = CancellationTokenSource.CreateLinkedTokenSource(
            _cancellationToken,
            cancellationToken);
        await _inner.WriteAsync(buffer, offset, count, linkedCancellation.Token);
        CommitWrite(count);
    }

    private void CheckWrite(int count)
    {
        _cancellationToken.ThrowIfCancellationRequested();

        if (count < 0 || _entryBytes > _maxEntryBytes - count)
        {
            throw new InvalidDataException(
                $"Archive entry exceeds the configured {_maxEntryBytes} byte extraction limit.");
        }

        var currentTotal = _getTotalBytes();
        if (currentTotal > _maxTotalBytes - count)
        {
            throw new InvalidDataException(
                $"Archive exceeds the configured {_maxTotalBytes} byte total extraction limit.");
        }
    }

    private void CommitWrite(int count)
    {
        _entryBytes += count;
        _addTotalBytes(count);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _inner.Flush();
        }

        base.Dispose(disposing);
    }

    public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
    public override void SetLength(long value) => throw new NotSupportedException();
    public override int Read(byte[] buffer, int offset, int count) => throw new NotSupportedException();
}
